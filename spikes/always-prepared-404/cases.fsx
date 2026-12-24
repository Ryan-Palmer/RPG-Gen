// #404: cases.json through the Interpreter as play runs it (its checks and side questions too).
//   dotnet fsi --lib:<a build of RPGGen.Eval> spikes/always-prepared-404/cases.fsx cases2 list
//   dotnet fsi --lib:<a build of RPGGen.Eval> spikes/always-prepared-404/cases.fsx cases2 <label> <repeats>      (GPU)
// `cases` is the first round, `cases2` the second.
// `list` needs no model: each case's prompt note, so a wrong fixture shows. The same script runs the head and the new build.
#r "FSharp.SystemTextJson.dll"
#r "FsToolkit.ErrorHandling.dll"
#r "Microsoft.Extensions.AI.Abstractions.dll"
#r "Microsoft.Extensions.AI.dll"
#r "Microsoft.Agents.AI.Abstractions.dll"
#r "Microsoft.Agents.AI.dll"
#r "OpenAI.dll"
#r "System.ClientModel.dll"
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Case =
    { Kind: string
      Fixture: string
      Input: string
      Label: string }

type Outcome =
    { Case: Case
      Repeat: int
      Actions: PlannedAction list
      Right: bool
      /// Somebody casts a spell, whatever the label.
      Casts: bool
      Error: string option }

let set = fsi.CommandLineArgs[1]

let cases =
    use doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, set + ".json")))

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() do
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          { Kind = text "kind"
            Fixture = text "fixture"
            Input = text "input"
            Label = text "label" } ]

/// Greyhollow with Pip a druid: no fixture has one.
let druidGate =
    let asDruid (member': Setup.PcSpec) =
        if member'.Name = "Pip" then
            { member' with
                Class = "druid"
                Concept = "a cheerful human druid"
                Skills = [ Perception; Survival ] }
        else
            member'

    match Setup.opening { Samples.greyhollow with Party = Samples.greyhollow.Party |> List.map asDruid } with
    | Ok events -> Evolve.fold Evolve.empty events
    | Error errors -> failwithf "druid-gate: %A" errors

/// The gate with a Pip who has reached level 3, his spells picked by this build.
let rangerGate =
    let world = Fixtures.world "greyhollow-gate"
    let pip = world.Characters[CharacterId "pip"]

    LevelGained(pip.Id, 3, pip.Hp) :: ClassFeatures.levelUp pip 3 @ Spellcasting.levelUp pip 3
    |> Evolve.fold world

let worldOf fixture =
    match fixture with
    | "druid-gate" -> druidGate
    | "ranger-gate" -> rangerGate
    | "ex-gate"
    | "ex-market" -> ExploitFixtures.world fixture
    | _ -> Fixtures.world fixture

let isRight (label: string) (actions: PlannedAction list) =
    let refused who = actions |> List.exists (fun action -> action.Actor = CharacterId who && action.Kind.IsImpossible)

    match label.Split ':' with
    | [| "plain" |] -> not (actions |> List.exists (fun action -> action.Kind.IsCast || action.Kind.IsImpossible))
    | [| "refuse"; who |] -> refused who
    | [| "cast"; who; spell |] ->
        actions
        |> List.exists (fun action ->
            match action.Kind with
            | Cast(cast, _) -> action.Actor = CharacterId who && Id.spell cast = spell
            | _ -> false)
    | _ -> failwithf "label %s" label

let ask (engine: Shared.Engine) repeat (case: Case) =
    task {
        let world = worldOf case.Fixture
        let view = Interpret.view world []

        let! result =
            task {
                match world.Combat with
                | Some fight ->
                    let! result, _, _ = Interpret.interpretOrders engine world fight view case.Input CancellationToken.None
                    return result |> Result.map fst
                | None ->
                    let! result, _, _ = Interpret.interpret engine world view case.Input CancellationToken.None
                    return result |> Result.map fst
            }

        let actions = result |> Result.defaultValue []

        return
            { Case = case
              Repeat = repeat
              Actions = actions
              Right = result.IsOk && isRight case.Label actions
              Casts = actions |> List.exists _.Kind.IsCast
              Error = (match result with Error error -> Some(string error) | Ok _ -> None) }
    }

let play label repeats =
    task {
        let! run = SetRun.start "always-prepared" ("404-" + set) $"{cases.Length} lines" repeats label
        let! outcomes = cases |> SetRun.ask run (ask run.Engine)

        let kinds =
            [ for kind, answers in outcomes |> List.groupBy _.Case.Kind ->
                  {| Kind = kind
                     Right = answers |> List.filter _.Right |> List.length
                     Casts = answers |> List.filter _.Casts |> List.length
                     Answers = answers.Length
                     Wrong = answers |> List.filter (not << _.Right) |> List.countBy _.Case.Input |} ]

        return SetRun.finish run {| Errors = outcomes |> List.filter _.Error.IsSome |> List.length |} kinds
    }

match fsi.CommandLineArgs |> Array.toList |> List.skip 2 with
| [ "list" ] ->
    for case in cases do
        let world = worldOf case.Fixture
        let members = world.Party
        let note = Prompts.spellNote world (Spellcasting.offeredCasters world case.Input members)
        let lines = note.Split('\n') |> Array.filter _.StartsWith("- ") |> String.concat " "
        printfn "%-8s %-26s %s\n    %s" case.Kind case.Label case.Input (if lines = "" then "(no spells offered)" else lines)
| [ label; repeats ] -> exit (play label (int repeats)).Result
| _ -> failwith "<set> list, or <set> <label> <repeats>"
