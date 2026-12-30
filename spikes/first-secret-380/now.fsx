// #380 again, offline and read-only: the secrets of the newest saved stories, one row for each plan (its longest story).
//   dotnet fsi spikes/first-secret-380/now.fsx <runs folder> <first run stamp> <out.jsonl>     (after building src/RPGGen.Eval)
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, since, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

type Held =
    { Truth: string
      Written: int
      EarnedOn: int option
      ToldOn: int option
      Clues: string list
      Found: int
      /// The event it leads to, by the arc or a side quest; "" for the plotter's own.
      What: string
      /// Who and what that event needs, as the plan has them.
      Needs: string list }

type Row =
    { Run: string
      Story: string
      /// The first run that holds this plan: a fork of an older story is no new plan.
      Begun: string
      Kind: string
      Pages: int
      Throughline: string
      Trouble: string
      Situation: string
      /// Act 1's front: whose, and what they want.
      Front: string
      Cause: string
      Cast: string list
      Secrets: Held list
      Page: string list }

let ofStory run story (pages: Page list) =
    let worlds =
        pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

    let last = List.last worlds

    let written =
        List.zip pages worlds
        |> List.collect (fun (page, world) -> world.Notebook.Secrets |> List.map (fun secret -> secret.Truth, page.Number))
        |> List.distinctBy fst

    match last.Arc, written with
    | Some arc, _ :: _ ->
        let beats = arc.Beats @ (last.Sides |> List.collect _.Beats)

        let line (entry: CastEntry) =
            let wants = entry.Wants |> Option.map (fun wants -> $" Wants: {wants}") |> Option.defaultValue ""
            $"{entry.Name}: {entry.Role}{wants}"

        let held (truth, page) =
            let beat = beats |> List.tryFind (fun beat -> beat.Lead = truth)
            let now = worlds |> List.rev |> List.pick (fun world -> world.Notebook.Secrets |> List.tryFind (fun one -> one.Truth = truth))

            { Truth = truth
              Written = page
              EarnedOn = now.EarnedOn
              ToldOn = now.ToldOn
              Clues = now.Clues |> List.map _.Text
              Found = now.Clues |> List.filter _.FoundOn.IsSome |> List.length
              What = beat |> Option.map _.What |> Option.defaultValue ""
              Needs = beat |> Option.map (_.Needs >> List.choose (fun key -> StoryArc.tryCast key arc) >> List.map line) |> Option.defaultValue [] }

        let front = arc.Acts.Head.Front
        let owner = front.Owner |> Option.bind (fun key -> StoryArc.tryCast key arc) |> Option.map _.Name |> Option.defaultValue "nobody"

        Some
            { Run = run
              Story = story
              Begun = run
              Kind = if StoryArc.fromFile arc then "campaign" elif last.Brief.IsSome then "brief" else "made"
              Pages = (List.last pages).Number
              Throughline = arc.Throughline
              Trouble = last.Trouble |> Option.defaultValue ""
              Situation = arc.Opening.Situation
              Front = $"{front.Name}: {owner} wants {front.Wants}"
              Cause = arc.Truth |> Option.defaultValue ""
              Cast = arc.Cast |> List.map line
              Secrets = written |> List.map held
              Page = pages |> List.map _.Narration }
    | _ -> None

let saved folder =
    let file = Path.Combine(folder, "pages.jsonl")

    if not (File.Exists file) then
        []
    else
        File.ReadLines file
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun saved -> $"{saved.Scenario}-s{saved.Seed}")
        |> List.choose (fun (story, pages) ->
            try
                ofStory (string (Path.GetFileName folder)) story (pages |> List.map _.Page |> List.sortBy _.Number)
            with error ->
                eprintfn $"{folder} {story}: {error.Message}"
                None)

let all =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> string (Path.GetFileName folder) >= since)
    |> Array.Parallel.collect (saved >> List.toArray)
    |> Array.toList

let plans =
    all
    |> List.groupBy _.Secrets.Head.Truth
    |> List.map (fun (_, group) ->
        { (group |> List.maxBy _.Pages) with Begun = group |> List.map _.Begun |> List.min })
    |> List.sortBy (fun one -> one.Run, one.Story)

File.WriteAllLines(out, plans |> List.map Json.serialize)
printfn $"{all.Length} stories with a secret, {plans.Length} different plans"
