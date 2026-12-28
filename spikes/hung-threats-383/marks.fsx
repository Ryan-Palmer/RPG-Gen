// #383: #288's blind marks on pages that held a waiting event (spikes/act-end-288/marks), split by whether the party won a
// look on the judged page, and by whether a sign of the waiting event had been found before it. R right to hold, W it could have been told, T told
// already, N makes no sense; a letter counts when both readers give it. No model. Build first.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core

let runs = "I:/Repos/RPGGen/evals/runs"
let marks = Path.Combine(__SOURCE_DIRECTORY__, "..", "act-end-288", "marks")
// The key names the judged page itself (held.fsx).
let offset = 0
let looks = set [ Perception; Investigation; Survival; Nature; Arcana ]

/// The event's own sign has been found: a clue of the secret that leads to it, or that secret earned.
let hasSign (world: World) (beat: Beat) =
    world.Notebook.Secrets
    |> List.exists (fun secret ->
        secret.Truth = beat.Lead && (secret.EarnedOn.IsSome || secret.Clues |> List.exists _.FoundOn.IsSome))

let rows file =
    File.ReadAllLines(Path.Combine(marks, file))
    |> Array.map (fun line -> line.Split '\t' |> Array.map _.Trim())
    |> Array.filter (fun cells -> fst (Int32.TryParse cells[0]))
    |> List.ofArray

let joined =
    [ for set in [ "held-551"; "held-mend" ] do
          let byItem file = rows file |> List.map (fun cells -> cells[0], cells) |> Map.ofList
          let one, two = byItem $"{set}-reader-1.tsv", byItem $"{set}-reader-2.tsv"
          for cells in rows $"{set}-key.tsv" do
              let name = cells[1].Split '/'
              let run = Directory.GetDirectories(runs, $"*-{name[0]}") |> Array.sortDescending |> Array.tryHead
              let story =
                  run
                  |> Option.bind (fun run ->
                      match RPGGen.Eval.StoryJudge.readStories run with
                      | Ok found -> found |> List.tryFind (fun story -> story.Scenario = name[1]) |> Option.map (fun story -> run, story)
                      | Error _ -> None)
              let look =
                  story
                  |> Option.bind (fun (_, story) -> story.Pages |> List.tryFind (fun page -> page.Number = int cells[2] + offset))
                  |> Option.map (fun page ->
                      page.Round.IsNone
                      && page.Rolls |> List.exists (function Checked(_, SkillCheck skill, _, _, true) -> looks.Contains skill | _ -> false))
              let sign =
                  story
                  |> Option.bind (fun (run, story) ->
                      Saved.turns (Path.GetFileName run, story) |> Seq.tryFind (fun turn -> turn.Page.Number = int cells[2]))
                  |> Option.exists (fun turn ->
                      let beats = StoryArc.atParty turn.Before
                      beats
                      |> List.tryFind (StoryArc.awaited turn.Before turn.Earlier >> List.isEmpty)
                      |> Option.orElse (List.tryHead beats)
                      |> Option.exists (hasSign turn.Before))
              let first, second = one[cells[0]], two[cells[0]]
              let mark = if first[1] = second[1] then first[1] else "split"
              let why = if first.Length > 2 then first[2] else ""
              set, cells[1] + (if sign then " SIGN" else ""), int cells[2], cells[3], look, mark, why ]

for look in [ true; false ] do
    for sign in [ true; false ] do
        let these = joined |> List.filter (fun (_, name, _, _, found, _, _) -> found = Some look && name.Contains " SIGN" = sign)
        printfn "won look %b, sign found %b: %d %A" look sign these.Length (these |> List.countBy (fun (_, _, _, _, _, mark, _) -> mark) |> List.sort)

printfn "items %d, page after not found %d" joined.Length (joined |> List.filter (fun (_, _, _, _, look, _, _) -> look.IsNone) |> List.length)
for look in [ Some true; Some false ] do
    let these = joined |> List.filter (fun (_, _, _, _, found, _, _) -> found = look)
    printfn "won look on the page after %A: %d pages: %A" look these.Length (these |> List.countBy (fun (_, _, _, _, _, mark, _) -> mark) |> List.sort)
for held, these in joined |> List.filter (fun (_, _, _, _, look, _, _) -> look = Some true) |> List.groupBy (fun (_, _, _, held, _, _, _) -> held) do
    printfn "  %s: %A | why %A" held (these |> List.countBy (fun (_, _, _, _, _, mark, _) -> mark)) (these |> List.map (fun (_, _, _, _, _, _, why) -> why) |> List.countBy id)
