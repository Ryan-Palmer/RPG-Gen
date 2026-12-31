/// #582: whom do the two softer rules (a trade in small letters; named by the storyteller before the state had them) let through
/// by name, and on which words? A real name here that no page told is a fault. No model.
///   dotnet fsi spikes/unnamed-582/told.fsx <first run>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let first = fsi.CommandLineArgs[1]
let small (text: string) = Regex.Matches(text, @"(?<![A-Za-z'-])[a-z][a-z'-]*") |> Seq.map _.Value |> Set.ofSeq

let ofStory (run: string, story: StoryJudge.Story) =
    Saved.turns (run, story)
    |> List.collect (fun last ->
        let pages = last.Earlier @ [ last.Page ]
        let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
        let strangers = Strangers.ofPages pages
        let told = List.zip pages worlds
        [ for page in pages do
              if page.Number > 0 then
                  for event in page.Events do
                      match event with
                      | CharacterCreated person when person.Kind = NonPlayer && not (strangers.Called.ContainsKey person.Id) ->
                          let words = PlayersView.ownNames person.Name - Set.unionMany [ small person.Visual; small person.Description; small person.Concept ]
                          let role = PlayersView.isRole (person.Name.Split ' ' |> Array.last) && not (person.Name.Contains " the ")
                          let isPerson = person.StatBlock |> Option.forall Creatures.isPeoples
                          let isPlain =
                              told
                              |> List.exists (fun (one, world) ->
                                  (one.Number >= page.Number
                                   && (PlayersView.ownWords one :: (one.Asides |> Option.defaultValue [] |> List.map _.Answer)
                                       |> List.exists (PlayersView.opensPerson world person)))
                                  || (one.Number <= page.Number && PlayersView.opensPerson world person one.Input))
                          if isPerson && not role && not words.IsEmpty && not isPlain && not (List.contains person.Id last.After.Party) then
                              let text = pages |> List.map PlayersView.ownWords |> String.concat " "
                              let isMet = worlds |> List.exists (fun world -> world.Characters.TryFind person.Id |> Option.exists (fun one -> one.Location = world.PartyLocation && not (one.Tags.Contains "hidden")))
                              let found = Regex.Match(text, "(?i)[^.!?]*\\b" + Regex.Escape(Seq.head words) + "\\b[^.!?]*")
                              yield person.Name + (if isMet then "" else " (NEVER MET)"), person.Visual, found.Value.Trim(), $"{run} {story.Scenario}/{story.Seed} p{page.Number}"
                      | _ -> () ])

Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
|> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, first) >= 0)
|> Array.Parallel.collect (fun run ->
    match (try StoryJudge.readStories run with error -> Error error.Message) with
    | Ok found -> found |> List.collect (fun story -> ofStory (Path.GetFileName run, story)) |> List.toArray
    | Error _ -> [||])
|> Array.sortBy (fun (name, _, _, _) -> name) |> Array.distinctBy (fun (name, _, _, where) -> name, where)
|> Array.iter (fun (name, look, words, where) -> printfn $"{name} | {look} | {words} | {where}")
