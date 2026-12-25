// #444: asking rolls that the roll check took away, and lines read as an ask to join. Saved pages, no model.
//   dotnet fsi spikes/won-over-444/rolls-count.fsx <runs folder> <first day> <out folder>
// The Interpreter's own answer (`page.Interpreted`) holds the skill; code adds whom it is against later, and an action whose roll
// was taken away keeps neither. So the person is read from the words: whoever here they or the intent name, else the only one here.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let runs, since, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

/// A rough sign, by words, that a role hides something: only to sort the pages for reading.
let telling =
    Regex(@"\b(secret\w*|stolen|disgraced|traitor|spy|impostor|smuggl\w*|thie\w*|corrupt|illicit|illegal|lookout|bribes?|contraband|criminal|hid(?:es|ing|den)|pretend\w*|lies|lied|lying)\b", RegexOptions.IgnoreCase)

let getsAnswers =
    function
    | SkillCheck(Persuasion | Deception | Intimidation | Performance | Insight) -> true
    | _ -> false

let turns =
    [ for run, story in Saved.stories runs do
          if String.CompareOrdinal(run, since) >= 0 then
              yield! Saved.turns (run, story) |> List.filter (fun turn -> turn.Page.Round.IsNone && turn.Page.Interpreted.IsSome) ]
    |> List.distinctBy (fun turn -> turn.Page.Narration)

/// Whom an action's roll for an answer is put to; none when nobody is here or it cannot be told.
let pressedBy (turn: Saved.Turn) (action: PlannedAction) =
    let world = turn.Before

    match action.Kind with
    | Check(_, check, _, _, _)
    | Contest(check, _, _) when getsAnswers check && List.contains action.Actor world.Party ->
        let company =
            World.present world
            |> List.filter (fun person -> person.Kind = NonPlayer && person.Life <> Dead && not (List.contains person.Id world.Party))

        match company |> List.filter (fun person -> PlayersView.named person.Name (turn.Page.Input + " " + action.Intent)), company with
        | named :: _, _ -> Some named
        | [], [ only ] -> Some only
        | _ -> None
    | _ -> None

let hides (world: World) (person: Character) =
    telling.IsMatch person.Concept
    || world.Notebook.Secrets |> List.exists (fun secret -> not (Notebook.earned secret) && PlayersView.named person.Name secret.Truth)

let isTaken (action: PlannedAction) =
    match action.Kind with
    | NoRoll reason -> reason.StartsWith "ordinary, no roll needed"
    | _ -> false

let isAskToJoin (action: PlannedAction) =
    match action.Kind with
    | Check("asked to join the party", _, _, _, _) | NoRoll("they come gladly" | "they will not hear of it") -> true
    | _ -> false

let rows =
    [ for turn in turns do
          let asked =
              turn.Page.Interpreted.Value.Answer
              |> List.choose (fun action -> pressedBy turn action |> Option.map (fun person -> action, person))

          let taken =
              asked
              |> List.filter (fun (action, _) ->
                  turn.Page.Actions |> List.exists (fun final -> final.Actor = action.Actor && isTaken final && (match action.Kind with Check(reason, _, _, _, _) -> (match final.Kind with NoRoll left -> left.Contains reason | _ -> false) | _ -> false)))

          turn, asked, taken ]

let withAsk = rows |> List.filter (fun (_, asked, _) -> not asked.IsEmpty)
let withTaken = rows |> List.filter (fun (_, _, taken) -> not taken.IsEmpty)
let ofHiders (rows: (Saved.Turn * _ * (PlannedAction * Character) list) list) = rows |> List.filter (fun (turn, _, people) -> people |> List.exists (snd >> hides turn.Before))
let anyRoll (turn: Saved.Turn) = turn.Page.Rolls |> List.exists (function Checked _ | Contested _ -> true | _ -> false)

printfn $"{rows.Length} turn pages outside fights, {rows |> List.map (fun (turn, _, _) -> turn.Run) |> List.distinct |> List.length} runs; with any roll: {rows |> List.filter (fun (turn, _, _) -> anyRoll turn) |> List.length}"
printfn $"the Interpreter planned an asking roll against somebody: {withAsk.Length}, against a likely hider: {(withAsk |> List.map (fun (turn, asked, _) -> turn, (), asked) |> ofHiders).Length}"
printfn $"the roll check took it away: {withTaken.Length}, against a likely hider: {(ofHiders (withTaken |> List.map (fun (turn, _, taken) -> turn, (), taken))).Length}; pages that then had no roll at all: {withTaken |> List.filter (fun (turn, _, _) -> not (anyRoll turn)) |> List.length}"

let joins = rows |> List.filter (fun (turn, _, _) -> turn.Page.Actions |> List.exists isAskToJoin)
printfn $"pages with an ask to join: {joins.Length}, of them typed: {joins |> List.filter (fun (turn, _, _) -> not (Commands.isCommand turn.Page.Input)) |> List.length}"

Directory.CreateDirectory out |> ignore

File.WriteAllLines(
    Path.Combine(out, "taken.md"),
    [ for turn, _, taken in withTaken do
          for action, person in taken do
              $"## {turn.Run} {turn.Story} p{turn.Page.Number} HIDER={hides turn.Before person}"
              $"{person.Name}: {person.Concept}"
              for secret in turn.Before.Notebook.Secrets do
                  if PlayersView.named person.Name secret.Truth then $"TRUTH: {secret.Truth}"
              $"PLAYER: {turn.Page.Input}"
              $"SAID: {turn.Page.Summary}"
              "" ]
)

File.WriteAllLines(
    Path.Combine(out, "joins.md"),
    [ for turn, _, _ in joins do
          if not (Commands.isCommand turn.Page.Input) then
              $"## {turn.Run} {turn.Story} p{turn.Page.Number}"
              $"PLAYER: {turn.Page.Input}"
              "" ]
)

// The different lines, for the question's labels (tune.fsx).
File.WriteAllLines(
    Path.Combine(out, "taken.jsonl"),
    [ for turn, _, taken in withTaken do
          for _, person in taken do
              turn, person ]
    |> List.distinctBy (fun (turn, _) -> turn.Page.Input)
    |> List.mapi (fun index (turn, person) ->
        Json.serialize
            {| id = $"s{index + 1}"
               name = person.Name
               concept = person.Concept
               before = turn.Earlier |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
               input = turn.Page.Input |})
)
