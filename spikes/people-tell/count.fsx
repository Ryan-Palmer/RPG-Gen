// People who are asked (after #380), offline: every page of the saved story runs where the player's line puts a question to
// somebody there, with what the game held then that they could tell, and what the page was told to do with it.
//   dotnet fsi spikes/people-tell/count.fsx <runs folder> <first run stamp> <out.jsonl>       (after building src/RPGGen.Eval)
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, since, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

type Held = { Kind: string; Text: string }

type Row =
    { Run: string
      Story: string
      Page: int
      People: string list
      Before: string
      Input: string
      Rolls: string list
      Beat: string
      Text: string
      Held: Held list
      /// Timings above zero: what the step's questions and nets did.
      Marks: string list }

let stems (text: string) =
    Pacing.words (text.Replace("-", " "))
    |> Array.filter (fun word -> word.Length > 2 && not (Pacing.stopWords.Contains word))
    |> Array.map (fun word -> word.Substring(0, min 5 word.Length))
    |> Set.ofArray

/// Wide on purpose: the readers say whether it is a question.
let mayAsk = Regex(@"\?|\b(ask|tell|question|press|demand|enquire|inquire|what|who|where|why|how)", RegexOptions.IgnoreCase)

let ofStory run story (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

    List.zip pages worlds
    |> List.pairwise
    |> List.indexed
    |> List.choose (fun (index, ((last, world), (page, _))) ->
        let earlier = List.truncate (index + 1) pages
        let company = Asked.company (PlayersView.world earlier world)

        let people =
            match Addressed.onPage world company None None page.Input with
            | Addressed.Only people
            | Addressed.Perhaps people -> people
            | Addressed.AnyoneHere -> company

        if people.IsEmpty || world.Combat.IsSome || page.Round.IsSome || not (mayAsk.IsMatch page.Input) then
            None
        else
            let asked = stems page.Input + (people |> List.map (_.Name >> stems) |> Set.unionMany)
            let near text = Set.intersect asked (stems text) |> Set.isEmpty |> not
            let isTheirs (character: Character) = people |> List.exists (fun person -> person.Id = character.Id)

            let held =
                [ for truth in Notebook.waiting world do yield { Kind = "truth"; Text = StoryArc.withPlace world truth }
                  for _, clue in Notebook.cluesOnOffer world page.Number do
                      match clue.Site with
                      | WithPerson id when people |> List.exists (fun person -> person.Id = id) -> yield { Kind = "clue-theirs"; Text = clue.Text }
                      | _ -> yield { Kind = "clue-other"; Text = clue.Text }
                  for person in people do
                      yield { Kind = "self"; Text = $"{person.Name}: {person.Concept}" }
                  for character, wants in Notebook.agendasHere world do
                      if isTheirs character then yield { Kind = "wants"; Text = $"{character.Name}: {wants}" }
                  for lore in world.Lore do
                      if near lore then yield { Kind = "lore"; Text = lore }
                  for fact in world.Facts do
                      if near $"{fact.Key} {fact.Value}" then yield { Kind = "fact"; Text = $"{fact.Key}: {fact.Value}" } ]

            Some
                { Run = run
                  Story = story
                  Page = page.Number
                  People = people |> List.map _.Name
                  Before = last.Narration
                  Input = page.Input
                  Rolls =
                    page.Rolls
                    |> List.choose (function
                        | Checked(actor, check, _, _, success) -> Some(sprintf "%s %A: %s" (Id.character actor) check (if success then "won" else "lost"))
                        | Unrolled _ -> None
                        | other -> Some((string other).Split('\n')[0]))
                  Beat = page.Beat
                  Text = page.Narration
                  Held = held
                  Marks = page.Timings |> Map.toList |> List.filter (snd >> (<) 0.0) |> List.map fst })

let saved folder =
    let file = Path.Combine(folder, "pages.jsonl")

    if not (File.Exists file) then
        []
    else
        File.ReadLines file
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun saved -> $"{saved.Scenario}-s{saved.Seed}")
        |> List.collect (fun (story, pages) ->
            let pages = pages |> List.map _.Page |> List.sortBy _.Number
            if pages.Head.Number = 0 then ofStory (string (Path.GetFileName folder)) story pages else [])

let rows =
    Directory.GetDirectories runs
    |> Array.filter (fun folder ->
        let name = string (Path.GetFileName folder)
        name >= since && name < "2027" && not (name.Contains "known"))
    |> Array.Parallel.collect (saved >> List.toArray)
    |> Array.distinctBy (fun row -> row.Input, row.Before)

File.WriteAllLines(out, rows |> Array.map Json.serialize)
printfn $"{rows.Length} pages may ask somebody something"
