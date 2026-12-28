// How dangers end in saved stories, by the rule that ended them, and what became of the foe (#570,
// docs/design/danger-ends.md). After #288's over.fsx, over every saved run; the same pages in two runs count once.
// No model. Usage: dotnet fsi spikes/danger-ends-570/ends.fsx <first run stamp> <out.jsonl>
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private args = fsi.CommandLineArgs |> Array.skip 1
let private runs = "I:/Repos/RPGGen/evals/runs"

/// NO's odds for the danger's question, by page.
let private answers (folder: string) =
    let file = Path.Combine(folder, "calls.jsonl")

    if not (File.Exists file) then
        Map.empty
    else
        [ for line in File.ReadLines file do
              if line.Contains "answercheck" then
                  let call = JsonDocument.Parse(line).RootElement

                  match call.TryGetProperty "Odds" with
                  | true, odds ->
                      for found in Regex.Matches(odds.ToString(), @"NO (\d\.\d+)") do
                          call.GetProperty("Number").GetInt32(), float found.Groups[1].Value
                  | _ -> () ]
        |> List.groupBy fst
        |> List.map (fun (page, odds) -> page, List.map snd odds)
        |> Map.ofList

let private why (world: World) (pages: Page list) (danger: Danger) (odds: float list) =
    let page = List.last pages

    let seen =
        { world with
            Notebook.Danger = Some danger }

    let foe = world.Characters.TryFind danger.Foe
    let sureNo = not odds.IsEmpty && odds |> List.forall (fun no -> no >= 0.8)
    let foes = Encounter.foesAt world world.PartyLocation

    if pages |> List.rev |> List.truncate Dangers.restPages |> List.exists _.Round.IsSome then
        "a fight"
    elif (Dangers.live pages seen).IsNone then
        match foe with
        | None -> "gone: no such foe"
        | Some foe when foe.Life <> Alive -> "gone: dead or down"
        | Some foe when foe.Attitude <> Hostile -> "calmed: no longer hostile"
        | Some foe when foe.Location <> world.PartyLocation ->
            if page.Events |> List.exists _.IsPartyMoved then "left: the party" else "left: the foe"
        | Some foe when not (Dangers.mayThreaten foe) -> "held: cannot attack"
        | _ when StoryArc.isSafe world -> "a safe place"
        | _ when StoryArc.closing world -> "the book closes"
        | _ when world.Combat.IsSome -> "a fight"
        | _ when foes |> List.exists (fun foe -> Dangers.isCast world foe.Id) -> "unfair: the story's own"
        | _ -> "unfair: too strong"
    elif page.Events |> List.exists _.IsLongRestEnded then
        "a long rest"
    else
        match danger.Stage with
        | _ when odds.IsEmpty -> "no answer kept"
        | _ when not sureNo ->
            if odds |> List.forall (fun no -> no <= 0.2) then "question: a sure yes" else "question: not sure"
        | DangerStage.Warned _ -> "a won roll"
        | _ -> "waited out"

let private hash (text: string) =
    (Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes text) |> Convert.ToHexString).Substring(0, 16)

let private rows =
    Directory.GetDirectories runs
    |> Array.sort
    |> Array.filter (fun run ->
        String.CompareOrdinal(Path.GetFileName run, args[0]) >= 0
        && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        let stories =
            try
                Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.defaultValue []
            with _ ->
                []

        [| for scenario, seed, pages in stories do
               let worlds = Pacing.worldsOf pages |> Array.ofList
               let odds = lazy answers (Path.Combine(run, "stories", $"{scenario}-s{seed}"))

               for index in 1 .. min pages.Length worlds.Length - 1 do
                   match worlds[index - 1].Notebook.Danger, worlds[index].Notebook.Danger with
                   | Some before, Some now when not before.Stage.IsOver && now.Stage.IsOver ->
                       let page = pages[index]
                       let world = worlds[index]
                       let upTo = List.take (index + 1) pages
                       let own = odds.Value |> Map.tryFind page.Number |> Option.defaultValue []
                       let foe = world.Characters.TryFind before.Foe
                       let rest = List.skip (index + 1) pages

                       let here (world: World) =
                           world.Characters.TryFind before.Foe
                           |> Option.exists (fun foe ->
                               foe.Life = Alive && foe.Attitude = Hostile && foe.Location = world.PartyLocation)

                       let staying =
                           worlds[index + 1 ..] |> Array.truncate (pages.Length - index - 1) |> Array.takeWhile here |> _.Length

                       let fightIn = rest |> List.tryFindIndex _.Round.IsSome

                       {| Key = hash (upTo |> List.map _.Narration |> String.concat "\n")
                          Run = Path.GetFileName run
                          Story = $"{scenario}/{seed}"
                          Page = page.Number
                          Foe = foe |> Option.map _.Name |> Option.defaultValue "?"
                          Kind = foe |> Option.bind _.StatBlock |> Option.defaultValue "?"
                          Concept = foe |> Option.map _.Concept |> Option.defaultValue "?"
                          Stage = $"{before.Stage}"
                          Why = why world upTo before own
                          No = own
                          Here = here world
                          Left = rest.Length
                          Staying = staying
                          FightIn = fightIn |> Option.map ((+) 1) |> Option.defaultValue 0
                          Input = page.Input
                          Beat = page.Beat
                          Narration = page.Narration
                          Before = pages[index - 1].Narration
                          Next = rest |> List.tryHead |> Option.map (fun next -> $"{next.Input}\n>> {next.Narration}") |> Option.defaultValue ""
                          Rolls = Slice.rolls world page.Rolls
                          Events = page.Events |> List.map Json.serialize |}
                   | _ -> () |])
    |> Array.distinctBy _.Key

File.WriteAllLines(args[1], rows |> Array.map Json.serialize)
printfn "dangers ended, each once: %d in %d stories" rows.Length (rows |> Array.distinctBy (fun row -> row.Run, row.Story) |> Array.length)
printfn "%-28s %5s %5s | of those here, with 3 pages or more after: %5s %7s %7s" "why" "all" "here" "n" "fight" "3+ on"

for why, group in rows |> Array.groupBy _.Why |> Array.sortByDescending (snd >> _.Length) do
    let here = group |> Array.filter _.Here
    let after = here |> Array.filter (fun row -> row.Left >= 3)

    printfn
        "%-28s %5d %5d | %46d %7d %7d"
        why
        group.Length
        here.Length
        after.Length
        (after |> Array.filter (fun row -> row.FightIn > 0 && row.FightIn <= 3) |> Array.length)
        (after |> Array.filter (fun row -> row.Staying >= 3) |> Array.length)
