// #493 and #497 (docs/design/arrives-again.md): saved pages told again by the storyteller alone, today's request beside
// the new one; the beat and the dice are the saved ones.
//   dotnet fsi spikes/same-images-381/again.fsx arrive|talk dry            (no model: what differs, one request)
//   dotnet fsi spikes/same-images-381/again.fsx arrive|talk play <label>   (through the GPU queue)
// The first forms of both cures are at b2070e70; the second forms, which this one asks for, are at e03cb037; neither is in the code. The set `<name>-2` holds unused pages.
#load "arms.fsx"

open System
open System.IO
open System.Net.Http
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Common
open Arms

type Place =
    { Run: string
      Scenario: string
      Seed: int
      Page: int }

let set, part = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let isArrive = set.StartsWith "arrive"

let turns =
    File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, $"{set}-rows.json"))
    |> Json.deserialize<Place list>
    |> orFail
    |> List.groupBy _.Run
    |> List.collect (fun (run, rows) ->
        let stories =
            match StoryJudge.readStories (Path.Combine(runs, run)) with
            | Ok stories -> stories
            | Error why ->
                printfn $"left out, {rows.Length} pages: {why}"
                []

        rows
        |> List.filter (fun _ -> not stories.IsEmpty)
        |> List.map (fun row ->
            let story = stories |> List.find (fun story -> story.Scenario = row.Scenario && story.Seed = row.Seed)
            let source = { Code = $"{run} {row.Scenario} s{row.Seed}"; Group = set; Run = run; Scenario = row.Scenario; Seed = row.Seed; Pages = 0 }
            turnsOf source story.Pages |> List.find (fun turn -> turn.Number = row.Page)))

/// The saved round's dice for each turn: a roll goes to whoever made it, a saving throw against a spell to
/// whoever rolled before it, which is right on every row here and not in general.
let outcome (turn: Turn) (fight: Combat) : RoundOutcome =
    let page = turn.Page

    let owner (current: CharacterId) roll =
        match roll with
        | Attacked(who, _, _, _, _, _, _, _) -> who
        | Checked(who, SavingThrow _, _, _, _) when who <> current -> current
        | Checked(who, _, _, _, _)
        | Contested(who, _, _, _, _)
        | Refused(who, _)
        | Skipped(who, _)
        | Unrolled who
        | DeathSave(who, _, _)
        | Closed(who, _, _) -> who
        | _ -> current

    let order = fight.Order |> List.map _.Id
    let rolls = page.Rolls |> List.skipWhile _.IsInitiative

    let owned, _ =
        rolls
        |> List.mapFold (fun current roll -> let who = owner current roll in (who, roll), who) order.Head

    { World = Evolve.fold turn.Before page.Events
      Rolls = page.Rolls
      Events = page.Events
      Fallbacks = []
      Added = []
      Taken = Map.empty
      Demanded = []
      Turns = order |> List.map (fun id -> id, owned |> List.filter (fst >> (=) id) |> List.map snd) }

let line (turn: Turn) : Replies.Line option =
    turn.After.Characters.Values
    |> Seq.tryPick (fun speaker ->
        let mark = $"{speaker.Name} says: “"
        let beat = turn.Page.Beat
        let at = beat.LastIndexOf(mark, StringComparison.Ordinal)

        if at >= 0 && beat.EndsWith "”" then
            Some { Speaker = speaker; Says = beat[at + mark.Length .. beat.Length - 2] }
        else
            None)

let requestOf (isNew: bool) (turn: Turn) =
    let parts = narratorParts turn
    let ask slice = Prompts.narrateUser slice parts.Said parts.Beat parts.Facts parts.Worn

    match turn.Page.Round, turn.Before.Combat with
    | Some round, Some fight ->
        let outcome = outcome turn fight
        let orders = Mechanics.hideFallen turn.Before turn.Page.Actions [] |> fst
        let told = RoundTurns.ofRound turn.Before outcome.World orders outcome
        let page = turn.Page
        let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""
        let after = outcome.World
        let seen = PlayersView.seenOn turn.Previous page.Events (String.concat "\n" [ page.Beat; page.Summary; shot ]) after
        ask (Slice.narratorsState true seen turn.Previous)
        + Prompts.roundNote round (Prompts.roundDice after told) ((if isNew then Prompts.begunNote turn.Before else "") + Prompts.downNote turn.Before after fight)
    | _ -> ask parts.Slice + parts.Unable + Prompts.lineNote (if isNew then turn.Previous else []) (line turn)

let chosen = turns |> List.filter (fun turn -> isArrive || (line turn).IsSome)
let changed = chosen |> List.filter (fun turn -> requestOf true turn <> requestOf false turn)
printfn $"{turns.Length} pages, {chosen.Length} with a request to rebuild, {changed.Length} where the new request differs"

if part = "dry" then
    for turn in List.except chosen turns do
        printfn $"no reply: {turn.Source.Code} p{turn.Number}: ...{turn.Page.Beat[max 0 (turn.Page.Beat.Length - 120) ..]}"

    for turn in List.except changed chosen do
        printfn $"the same: {turn.Source.Code} p{turn.Number}"

    printfn "%s" (requestOf true changed.Head)
else
    let out = Path.Combine(runs, DateTime.Now.ToString "yyyyMMdd-HHmmss" + "-" + fsi.CommandLineArgs[3]) |> Directory.CreateDirectory
    let mode = (ModelGuard.detect "before the probe").Result
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let client = Llm.chatClient http Llm.defaults

    let arms =
        match set, isArrive with
        // Tuning: today's pages are those of 20261225-045006-493-rows and -044707-497-rows.
        | "arrive", _ -> [ for n in 1..3 -> $"new{n}", true ]
        | "talk", _ -> [ "new1", true ]
        | _, true ->
            [ for n in 1..3 do
                  $"today{n}", false
                  $"new{n}", true ]
        | _ -> [ "today1", false; "today2", false; "new1", true ]

    [ for turn in chosen do
          for name, isNew in arms -> turn, name, isNew ]
    |> TaskSeq.ofList
    |> TaskSeq.iterAsync (fun (turn, name, isNew) ->
        task {
            let agent = Llm.agent client "narrator" Prompts.narrator 0.9f
            let! items = Llm.stream agent (requestOf isNew turn) Threading.CancellationToken.None |> TaskSeq.toListAsync

            let text =
                items |> List.choose (function Llm.Delta(text, _) -> Some text | _ -> None) |> String.Concat |> _.Trim()

            let line = line turn
            let there = line |> Option.forall (Replies.isOnPage text)

            let row =
                Json.serialize
                    {| Arm = name
                       Story = turn.Source.Code
                       Number = turn.Number
                       Input = turn.Page.Input
                       Beat = turn.Page.Beat
                       Dice = (requestOf false turn).Split("What each turn's dice did, in turn order:") |> Array.skip 1 |> String.concat ""
                       Before = (List.last turn.Previous).Narration
                       Changed = List.contains turn changed
                       LineThere = there
                       Capped = items |> List.exists _.IsCapped
                       // As play adds a line that the storyteller left out.
                       Text = (match line with Some line when not there -> text + Replies.paragraph line | _ -> text) |}

            File.AppendAllText(Path.Combine(out.FullName, "told.jsonl"), row + "\n")
        })
    |> _.Wait()

    printfn $"{out.FullName}"
    (ModelGuard.ensure (ModelGuard.live mode) "after the probe (its result is not valid)").Wait()
