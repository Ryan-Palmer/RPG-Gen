// #380 step 2: the readers' files of story runs, the arms mixed, and what code counts. No model.
// Needs C's build (`claude/truth-380-call`): v2 has no `World.secretTruth`.
//   dotnet fsi spikes/first-mystery-380/play.fsx <out folder> <arm>=<run folder>...     (after `dotnet build RPGGen.slnx`; an
// arm may have several runs, one for each seed)
// Each story file names its first mystery by the lead of the beat (what the party meets), in every arm: the secret would show the arm.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]

let arms =
    fsi.CommandLineArgs |> List.ofArray |> List.skip 2 |> List.map (fun arg -> let at = arg.IndexOf '=' in arg.Substring(0, at), arg.Substring(at + 1))

type Story =
    { Arm: string
      Id: string
      Lead: string
      Pages: Page list
      Earned: bool
      Reached: int }

let stories =
    [ for arm, run in arms do
          for scenario, seed, pages in Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.defaultWith failwith do
              let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
              let last = List.last worlds
              let beats = (last.Arc |> Option.map _.Beats |> Option.defaultValue []) @ (last.Sides |> List.collect _.Beats)

              match worlds |> List.tryPick (fun world -> List.tryHead world.Notebook.Secrets) with
              | None -> printfn $"{arm} {scenario} s{seed}: no secret"
              | Some first ->
                  let beat = beats |> List.tryFind (fun beat -> World.secretTruth beat = first.Truth || beat.Lead = first.Truth)

                  { Arm = arm
                    Id = $"{scenario}-s{seed}"
                    Lead = beat |> Option.map _.Lead |> Option.defaultValue first.Truth
                    Pages = pages
                    Earned = last.Notebook.Secrets |> List.exists (fun secret -> secret.Truth = first.Truth && secret.EarnedOn.IsSome)
                    Reached = beats |> List.filter _.Reached.IsSome |> List.length } ]

/// Only the stories that every arm has.
let shared = stories |> List.groupBy _.Id |> List.filter (fun (_, held) -> held.Length = (arms |> List.distinctBy fst).Length) |> List.collect snd

let mixed = shared |> List.randomShuffleWith (Random 380) |> List.mapi (fun index story -> $"p%02d{index + 1}", story)
Directory.CreateDirectory(Path.Combine(out, "stories")) |> ignore

for id, story in mixed do
    File.WriteAllText(
        Path.Combine(out, "stories", $"{id}.md"),
        String.concat
            "\n\n"
            [ yield "FIRST MYSTERY (what the party meets): " + story.Lead
              for page in story.Pages do
                  yield $"## Page {page.Number}\nPlayer: {page.Input}\n\n{page.Narration}" ]
    )

File.WriteAllLines(Path.Combine(out, "key.tsv"), mixed |> List.map (fun (id, story) -> $"{id}\t{story.Arm}\t{story.Id}"))

for arm, own in shared |> List.groupBy _.Arm do
    printfn $"{arm}: {own.Length} stories, {own |> List.sumBy (_.Pages >> List.length)} pages; first secret earned {own |> List.filter _.Earned |> List.length}; beats reached {own |> List.sumBy _.Reached}"
