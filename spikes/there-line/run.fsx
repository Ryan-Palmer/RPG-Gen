// Asks the Resolver, as play does, for a page after set dice, and writes its beat and summary. One build for each run (see arms.sh).
//   dotnet fsi run.fsx <evals/runs> <lines.json> <out.jsonl> <kinds> [check]     check: no model, the worlds and the note alone
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open Saved

type Act = { Actor: string; Check: string; Intent: string; Won: bool }
type Line = { Id: string; Kind: string; Run: string; Story: string; Page: int; Thing: string; Input: string; Acts: Act list }

let args = fsi.CommandLineArgs
let isCheck = args.Length > 5

let lines =
    Text.Json.JsonSerializer.Deserialize<Line[]>(
        File.ReadAllText args[2],
        Text.Json.JsonSerializerOptions(PropertyNameCaseInsensitive = true)
        |> fun options -> options.Converters.Add(Text.Json.Serialization.JsonFSharpConverter()); options
    )
    |> List.ofArray
    |> List.filter (fun line -> args[4].Contains line.Kind)

let found =
    stories args[1]
    |> Seq.collect (fun (run, story) ->
        let name = $"{story.Scenario}/{story.Seed}"
        let wanted = lines |> List.filter (fun line -> run.EndsWith("-" + line.Run) && line.Story = name)
        if wanted.IsEmpty then [] else
            let pages = turns (run, story)
            [ for line in wanted do
                  match pages |> List.tryFind (fun turn -> turn.Page.Number = line.Page) with
                  | Some turn when turn.Before.Items.Values |> Seq.exists (fun item -> item.Name = line.Thing && item.Holder = InLocation turn.Before.PartyLocation) -> line, turn
                  | _ -> () ])
    |> Seq.distinctBy (fun (line, _) -> line.Id)
    |> Seq.sortBy (fun (line, _) -> line.Id)
    |> List.ofSeq

printfn "%d of %d lines have their world" found.Length lines.Length
let missing = lines |> List.filter (fun line -> found |> List.forall (fun (other, _) -> other.Id <> line.Id))
if not missing.IsEmpty then printfn "missing %A" (missing |> List.map _.Id)

let kindOf =
    function
    | "Investigation" -> SkillCheck Investigation
    | "Perception" -> SkillCheck Perception
    | "Survival" -> SkillCheck Survival
    | "Athletics" -> SkillCheck Athletics
    | other -> failwith other

let mechanicsOf world (line: Line) : Mechanics.Outcome =
    let played =
        [ for act in line.Acts do
              let who = CharacterId act.Actor
              if not (List.contains who world.Party) then failwith $"{line.Id}: {act.Actor} is not in the party"
              let check = kindOf act.Check
              let face = if act.Won then 16 else 4
              { Actor = who; Intent = act.Intent; Kind = Check("the outcome is uncertain", check, Medium, Normal, None) },
              [ Checked(who, check, 15, { Faces = [ face ]; Kept = face; Modifier = 2; Total = face + 2; Advantage = Normal }, act.Won) ] ]
    { World = world; Rolls = played |> List.collect snd; Events = []; Attacked = Set.empty; Rested = false; Played = played }

let engine = { Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults with Notebook = true }
let out = new StreamWriter(args[3], AutoFlush = true)

for line, turn in found do
    let world = turn.Before
    let mechanics = mechanicsOf world line

    if isCheck then
        printfn "%s %s fight:%b %s" line.Id line.Thing world.Combat.IsSome (OutcomePrompts.note world world mechanics turn.Earlier line.Input)
    else
        let answer =
            try
                Resolve.resolveWith
                    None None None None [] None None false None None None None None
                    engine world mechanics turn.Earlier line.Input (mechanics.Played |> List.map fst) (Rng.seeded 1UL) ignore CancellationToken.None
                |> _.Result
            with error -> Error $"{error.GetBaseException().Message}"

        match answer with
        | Ok resolved ->
            out.WriteLine(Json.serialize {| Id = line.Id; Kind = line.Kind; Thing = line.Thing; Input = line.Input; Beat = resolved.Resolution.Beat; Summary = resolved.Resolution.Summary; Ops = resolved.Resolution.Ops |})
            printfn "%s ok" line.Id
        | Error why ->
            out.WriteLine(Json.serialize {| Id = line.Id; Kind = line.Kind; Error = string why |})
            printfn "%s ERROR %A" line.Id why
