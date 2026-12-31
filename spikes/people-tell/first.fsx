// People as a page first shows them, offline: everybody a page of the saved story runs made, with what brought them there
// and whether the player speaks to them on the next pages.
//   dotnet fsi spikes/people-tell/first.fsx <runs folder> <first run stamp> <out.jsonl>       (after building src/RPGGen.Eval)
// Only folders with a story run's scorecard: the mechanics sheets have none, and stay shut.
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, since, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

type Row =
    { Run: string
      Story: string
      Page: int
      Name: string
      Concept: string
      Description: string
      StatBlock: string option
      Attitude: string
      /// What brought them to the page, and the words that source has of them.
      Source: string
      Written: string
      Input: string
      Beat: string
      Text: string
      /// Within three pages the player's line names them, or speaks to whoever is there.
      Spoken: string option }

let speaks =
    Regex(@"[""“?]|\b(ask|tell|say|speak|talk|call|question|greet|press|demand|persuade|calm|comfort|soothe|reassure|offer|convince)", RegexOptions.IgnoreCase)

let ofStory run story (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for index, page in List.indexed pages do
          let before, after = worlds[index], worlds[index + 1]
          let marked name = page.Timings.TryFind name |> Option.exists ((<) 0.0)

          let reached =
              page.Events @ (page.Arced |> Option.defaultValue [])
              |> List.choose (function
                  | BeatReached(key, _) -> Some key
                  | _ -> None)

          let beats = (after.Arc |> Option.map _.Beats |> Option.defaultValue []) @ (after.Sides |> List.collect _.Beats)
          let entries = (after.Arc |> Option.map _.Cast |> Option.defaultValue []) @ (after.Sides |> List.collect _.Cast)

          let events =
              [ for beat in beats do if List.contains beat.Key reached then beat.What
                for note in before.Notebook.Pending do
                    match note with
                    | Complication(Some step) -> step
                    | _ -> () ]

          for event in page.Events do
              match event with
              | CharacterCreated person when person.Kind = NonPlayer && Srd.talks person.StatBlock && not (after.Party |> List.contains person.Id) ->
                  let source, written =
                      match entries |> List.tryFind (fun entry -> entry.Bound |> Option.exists (fst >> (=) (EntityRef.Character person.Id))) with
                      | _ when page.Number = 0 -> "opening", person.Concept
                      | Some entry -> "act", String.concat " / " (entry.Role :: Option.toList entry.Wants @ events)
                      | None when after.Residents |> List.exists (fun resident -> Names.nameKey resident.Name = Names.nameKey person.Name) -> "resident", person.Concept
                      | None when not events.IsEmpty || marked "eventoffered" || marked "eventdue" -> "event", String.concat " / " events
                      | None when marked "journey" || page.Events |> List.exists _.IsPartyMoved -> "moved", ""
                      | None -> "page", ""

                  let spoken =
                      List.zip pages worlds.Tail
                      |> List.pairwise
                      |> List.filter (fun ((last, _), _) -> last.Number >= page.Number && last.Number < page.Number + 3)
                      |> List.tryPick (fun ((last, world), (next, _)) ->
                          let company = Asked.company (PlayersView.world (pages |> List.takeWhile (fun other -> other.Number <= last.Number)) world)
                          let isThem = List.exists (fun (other: Character) -> other.Id = person.Id)

                          let named =
                              match Addressed.onPage world company None None next.Input with
                              | Addressed.Only people
                              | Addressed.Perhaps people -> isThem people
                              | Addressed.AnyoneHere -> company.Length = 1 && isThem company

                          if named && speaks.IsMatch next.Input then Some next.Input else None)

                  { Run = run
                    Story = story
                    Page = page.Number
                    Name = person.Name
                    Concept = person.Concept
                    Description = person.Description
                    StatBlock = person.StatBlock
                    Attitude = string person.Attitude
                    Source = source
                    Written = written
                    Input = page.Input
                    Beat = page.Beat
                    Text = page.Narration
                    Spoken = spoken }
              | _ -> () ]

let rows =
    Directory.GetDirectories runs
    |> Array.filter (fun folder ->
        let name = string (Path.GetFileName folder)

        name >= since
        && name < "2027"
        && not (name.Contains "known" || name.Contains "sheet")
        && File.Exists(Path.Combine(folder, "scorecard.json"))
        && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.collect (fun folder ->
        File.ReadLines(Path.Combine(folder, "pages.jsonl"))
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun saved -> $"{saved.Scenario}-s{saved.Seed}")
        |> List.collect (fun (story, pages) ->
            let pages = pages |> List.map _.Page |> List.sortBy _.Number
            if pages.Head.Number = 0 then ofStory (string (Path.GetFileName folder)) story pages else [])
        |> List.toArray)
    // Runs that go on from one saved story hold its pages again.
    |> Array.distinctBy (fun row -> row.Name, row.Text)

File.WriteAllLines(out, rows |> Array.map Json.serialize)
printfn $"{rows.Length} people"
for source, group in rows |> Array.countBy _.Source do printfn $"{source}: {group}"
