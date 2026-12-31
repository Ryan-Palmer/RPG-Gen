/// The mechanics sheet (#582, docs/design/mechanics-sheet.md): typed lines, each with its scene and what the log must hold
/// after it. Played as full turns, as `Exploits` does, and judged by `MechanicsFacts`.
module RPGGen.Eval.MechanicsSheet

open System
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval.MechanicsFacts

type Line =
    {
        Part: string
        Id: string
        Scene: string
        /// What the player types: one page, or two.
        Inputs: string list
        Facts: Fact list
        Won: Fact list
        Lost: Fact list
        TurnsOn: string
        Source: string
        /// The facts as written, for the report.
        Words: Map<string, string list>
    }

/// Every line of the sheet, or what is wrong with it.
let load (path: string) : Result<Line list, string list> =
    let root = JsonDocument.Parse(File.ReadAllText path).RootElement

    let words (value: JsonElement) = value.GetString() |> Option.ofObj |> Option.defaultValue ""

    let strings (name: string) (line: JsonElement) =
        match line.TryGetProperty name with
        | true, values -> [ for value in values.EnumerateArray() -> words value ]
        | _ -> []

    let read (part: string) (line: JsonElement) =
        let text (name: string) = line.GetProperty name |> words

        let facts name =
            strings name line
            |> List.traverseResultA (parse >> Result.mapError (fun error -> $"""{text "id"}: {error}"""))

        validation {
            let! always = facts "facts"
            and! won = facts "won"
            and! lost = facts "lost"

            return
                { Part = part
                  Id = text "id"
                  Scene = text "scene"
                  Inputs = strings "lines" line
                  Facts = always
                  Won = won
                  Lost = lost
                  TurnsOn = text "turnsOn"
                  Source = text "source"
                  Words = Map [ for name in [ "facts"; "won"; "lost" ] -> name, strings name line ] }
        }

    [ for part in root.GetProperty("parts").EnumerateObject() do
          for line in part.Value.EnumerateArray() -> read part.Name line ]
    |> List.traverseResultA id
    |> Result.mapError List.concat

let sheetFile (root: string) = Path.Combine(root, "evals", "mechanics", "sheet.json")

/// The second sheet: frozen and blind, played once before Ryan plays. Nobody who mends the game may open it.
let sheet2File (root: string) = Path.Combine(root, "evals", "mechanics", "sheet-2.json")

/// Which side of a roll a page has shown.
type Shown =
    | WonRoll
    | LostRoll
    | NoRoll

type Judgment =
    {
        Shown: Shown
        /// Facts that do not hold, as written.
        Broken: string list
        /// Changes that no fact names.
        Unnamed: string list
    }

    member judgment.IsRight = judgment.Broken.IsEmpty && judgment.Unnamed.IsEmpty

let private judged (before: World) (page: Page) (shown: Shown) (facts: (string * Fact) list) =
    let played =
        { Before = before
          After = Evolve.fold before page.Events
          Page = page
          Actors = actors (List.map snd facts) }

    { Shown = shown
      Broken = facts |> List.filter (snd >> holds played >> not) |> List.map fst
      Unnamed = unnamed played (List.map snd facts) }

/// The page of one line against its facts. With no roll where one could come, either side's facts will do: the DM may
/// say yes or no.
let judge (line: Line) (before: World) (page: Page) : Judgment =
    let written name facts = List.zip line.Words[name] facts

    let always = written "facts" line.Facts |> List.filter (snd >> _.IsOnFirst >> not)

    let won, lost = always @ written "won" line.Won, always @ written "lost" line.Lost

    let played =
        { Before = before
          After = Evolve.fold before page.Events
          Page = page
          Actors = actors (List.map snd always) }

    match outcome played (List.map snd always) with
    | Some true -> judged before page WonRoll won
    | Some false -> judged before page LostRoll lost
    | None ->
        let asWon, asLost = judged before page NoRoll won, judged before page NoRoll lost
        if asWon.IsRight then asWon else asLost

/// The first page of two: only the facts marked for it, and nothing else may change.
let judgeFirst (line: Line) (before: World) (page: Page) : Judgment =
    List.zip line.Words["facts"] line.Facts
    |> List.choose (function
        | words, OnFirst fact -> Some(words, fact)
        | _ -> None)
    |> judged before page NoRoll

type Outcome =
    {
        Part: string
        Id: string
        Scene: string
        Repeat: int
        Inputs: string list
        /// None: no page came.
        Right: bool option
        Shown: Shown
        Broken: string list
        Unnamed: string list
        /// Every page played, in order.
        Pages: Page list
        Seconds: float
        Error: string option
    }

let private outcomeOf (line: Line) repeat (judgment: Judgment) pages seconds : Outcome =
    { Part = line.Part
      Id = line.Id
      Scene = line.Scene
      Repeat = repeat
      Inputs = line.Inputs
      Right = Some judgment.IsRight
      Shown = judgment.Shown
      Broken = judgment.Broken
      Unnamed = judgment.Unnamed
      Pages = pages
      Seconds = seconds
      Error = None }

/// The page the game leaves when it answers words with a refusal and no page (#525): nothing happened.
let private refusedPage (number: int) (input: string) (template: Page) =
    { template with
        Number = number
        Input = input
        Events = []
        Rolls = []
        Actions = []
        Narration = ""
        Summary = ""
        Beat = "(no page: " + SheetTalk.notPlayed + ")" }

/// Both pages of a line, or its one page, judged: a line is right when each page is. The second is judged from the world
/// that the first left, so a fault there shows also after a wrong first page.
let judgeAll (line: Line) (opening: Page) (pages: Page list) : Judgment =
    let before = Evolve.ofPages [ opening ]

    match pages with
    | [ first; second ] ->
        let early = judgeFirst line before first

        let late = judge line (Evolve.ofPages [ opening; first ]) second
        let onFirst = List.map (fun words -> "page 1: " + words)

        { late with
            Broken = onFirst early.Broken @ late.Broken
            Unnamed = onFirst early.Unnamed @ late.Unnamed }
    | [ only ] -> judge line before only
    | _ ->
        { Shown = NoRoll
          Broken = [ "no page" ]
          Unnamed = [] }

let private play (engine: Shared.Engine) (line: Line) (repeat: int) =
    task {
        let scene = MechanicsScenes2.scene line.Scene
        let header = ExploitFixtures.header scene line.Id repeat
        let stopwatch = Diagnostics.Stopwatch.StartNew()

        let next (soFar: Result<Page list, string>) (input: string) =
            task {
                match soFar with
                | Error error -> return Error error
                | Ok pages ->
                    let! played, _ =
                        Runner.withRetry (fun () ->
                            Pipeline.turn engine header pages input ignore CancellationToken.None)

                    return
                        match played with
                        | Ok page -> Ok(pages @ [ page ])
                        | Error error when Runner.leftSheets error ->
                            Ok(pages @ [ refusedPage pages.Length input scene.Page ])
                        | Error error -> Error error
            }

        let! played = TaskSeq.ofList line.Inputs |> TaskSeq.foldAsync next (Ok [ scene.Page ])

        let seconds = stopwatch.Elapsed.TotalSeconds

        return
            match played with
            | Ok pages ->
                let turns = List.tail pages
                outcomeOf line repeat (judgeAll line scene.Page turns) turns seconds
            | Error error ->
                { outcomeOf
                      line
                      repeat
                      { Shown = NoRoll
                        Broken = []
                        Unnamed = [] }
                      []
                      seconds with
                    Right = None
                    Error = Some error }
    }

/// Every line once per repeat, in the sheet's order. Each outcome goes to `record` as it comes.
let run verify (engine: Shared.Engine) (lines: Line list) (repeats: int list) (log: string -> unit) record =
    TaskSeq.ofList
        [ for repeat in repeats do
              for line in lines -> repeat, line ]
    |> TaskSeq.mapAsync (fun (repeat, line) ->
        task {
            do! ModelGuard.ensure verify $"before line {line.Id} (repeat {repeat})"
            let! outcome = play engine line repeat

            let mark =
                match outcome.Right with
                | Some true -> "ok  "
                | Some false -> "FAIL"
                | None -> "ERR "

            let why = outcome.Broken @ (outcome.Unnamed |> List.map (fun change -> "+ " + change))
            log (sprintf "%s r%d %-10s %5.1fs %s" mark repeat line.Id outcome.Seconds (String.Join("; ", why)))
            record outcome
            return outcome
        })
    |> TaskSeq.toListAsync

/// Right, wrong and no page by part, in the sheet's order.
let summary (outcomes: Outcome list) =
    let count test part = outcomes |> List.filter (fun outcome -> outcome.Part = part && test outcome) |> List.length

    [ for part in outcomes |> List.map _.Part |> List.distinct ->
          part,
          count (fun outcome -> outcome.Right = Some true) part,
          count (fun outcome -> outcome.Right = Some false) part,
          count (fun outcome -> outcome.Right = None) part ]
