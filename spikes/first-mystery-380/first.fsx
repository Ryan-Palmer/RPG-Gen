// #380, offline and read-only: the first secret of every saved story, the arc's beat it was made from, and what became of it.
//   dotnet fsi spikes/first-mystery-380/first.fsx <runs folder> <first run stamp> <out.jsonl>     (after `dotnet build RPGGen.slnx`)
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, since, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

type First =
    { Run: string
      Story: string
      Pages: int
      /// The page after which the first secret stood in the notebook.
      Written: int
      /// Copied from the lead of a beat of the arc, or of a side quest; else the plotter's own.
      FromLead: bool
      Truth: string
      /// What really happens or is there, by the beat it was made from.
      What: string
      Clues: string list
      Found: int
      EarnedOn: int option
      ReachedOn: int option
      /// Every other secret the story ever held.
      Others: string list
      /// The arc's strong start.
      Situation: string
      Opening: string }

let ofStory run story (pages: Page list) =
    let worlds =
        pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

    let last = List.last worlds

    List.zip pages worlds
    |> List.tryFind (fun (_, world) -> not world.Notebook.Secrets.IsEmpty)
    |> Option.map (fun (page, world) ->
        let secret = world.Notebook.Secrets.Head
        let now = last.Notebook.Secrets |> List.tryFind (fun one -> one.Truth = secret.Truth) |> Option.defaultValue secret

        let beat =
            last.Arc
            |> Option.bind (fun arc -> arc.Beats |> List.tryFind (fun beat -> beat.Lead = secret.Truth))
            |> Option.orElse (last.Sides |> List.collect _.Beats |> List.tryFind (fun beat -> beat.Lead = secret.Truth))

        { Run = run
          Story = story
          Pages = (List.last pages).Number
          Written = page.Number
          FromLead = beat.IsSome
          Truth = secret.Truth
          What = beat |> Option.map _.What |> Option.defaultValue ""
          Clues = now.Clues |> List.map _.Text
          Found = now.Clues |> List.filter _.FoundOn.IsSome |> List.length
          EarnedOn = now.EarnedOn
          ReachedOn = beat |> Option.bind _.Reached
          Others = worlds |> List.collect (_.Notebook.Secrets >> List.map _.Truth) |> List.distinct |> List.filter ((<>) secret.Truth)
          Situation = last.Arc |> Option.map _.Opening.Situation |> Option.defaultValue ""
          Opening = pages.Head.Narration })

let all =
    Directory.GetDirectories runs
    |> Array.sort
    |> Array.filter (fun folder -> string (Path.GetFileName folder) >= since)
    |> Array.Parallel.collect (fun folder ->
        let file = Path.Combine(folder, "pages.jsonl")

        if not (File.Exists file) then
            [||]
        else
            File.ReadLines file
            |> Seq.filter (fun line -> line.Trim() <> "")
            |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
            |> Seq.toList
            |> List.groupBy (fun saved -> $"{saved.Scenario}-s{saved.Seed}")
            |> List.map (fun (story, pages) -> string (Path.GetFileName folder), story, pages |> List.map _.Page |> List.sortBy _.Number)
            |> List.toArray)
    |> Array.toList

let firsts = all |> List.choose (fun (run, story, pages) -> ofStory run story pages)

// Forks and replays share a plan: a plan counts once, in its longest story.
let plans =
    firsts |> List.groupBy _.Truth |> List.map (fun (_, group) -> group |> List.maxBy _.Pages) |> List.sortBy (fun one -> one.Run, one.Story)

File.WriteAllLines(out, plans |> List.map Json.serialize)
let count test = plans |> List.filter test |> List.length
printfn $"{all.Length} stories, {firsts.Length} with a secret, {plans.Length} different first secrets"
printfn $"copied from a beat's lead {count _.FromLead}; written on page 0 {count (fun one -> one.Written = 0)}, 1 {count (fun one -> one.Written = 1)}, later {count (fun one -> one.Written > 1)}"
printfn $"earned {count _.EarnedOn.IsSome}; its beat reached {count _.ReachedOn.IsSome}; never another secret {count _.Others.IsEmpty}"

for low, high in [ 0, 5; 6, 9; 10, 19; 20, 99 ] do
    let some = plans |> List.filter (fun one -> one.Pages >= low && one.Pages <= high)
    printfn $"""  {low} to {high} pages: {some.Length}; earned {some |> List.filter _.EarnedOn.IsSome |> List.length}; reached {some |> List.filter _.ReachedOn.IsSome |> List.length}; no other secret {some |> List.filter _.Others.IsEmpty |> List.length}"""
