// Everybody whom the Bestiary says fled: where they and the party stood as they moved off. And the DM's words in notes, looks
// and places, each with whether the players could know it. No model.
#load "leaks.fsx"
open RPGGen.Core
open RPGGen.Server
open Leaks

let read =
    [ for name, pages in all do
          name, pages, StoryView.ofStory { Header = header "20260101-000000-a-tale"; Pages = pages } ]

let shapes =
    [ for name, pages, view in read do
          for person in view.People |> List.filter (fun person -> person.Fate = "fled") do
              let id = CharacterId person.Id
              let before = Evolve.ofPages (pages |> List.filter (fun page -> page.Number < person.LastSeen))
              let page = pages |> List.find (fun page -> page.Number = person.LastSeen)
              let events = Evolve.pageEvents page
              let worlds = List.scan Evolve.evolve before events
              let moves = events |> List.indexed |> List.filter (fun (_, event) -> match event with CharacterMoved(who, _) -> who = id | _ -> false)
              let party = events |> List.tryFindIndex (function PartyMoved _ -> true | _ -> false)
              let at, _ = List.last moves
              let stood = worlds[at].PartyLocation
              let from = worlds[at].Characters[id].Location
              let toward = worlds[at + 1].Characters[id].Location
              let shape =
                  match party with
                  | None -> "the party stayed"
                  | Some gone when gone < at -> if toward = before.PartyLocation then "party gone first, they go back to where it was" else "party gone first, they go elsewhere"
                  | Some _ -> if from = toward then "moved to where they were" elif toward = stood then "they came to the party, which then left" else "they go, then the party"
              (shape, person.Attitude), $"{person.Name} {name} p{page.Number}" ]

for key, some in shapes |> List.groupBy fst |> List.sort do
    printfn "SHAPE %A %d, such as %s" key some.Length (snd some.Head)

for name, pages, view in read do
    let world = Evolve.ofPages pages
    let visited = Evolve.visited (pages |> List.collect Evolve.pageEvents)
    let hidden = secrets pages world
    for place in view.Map.Places do
        if place.Description <> "" && not (visited.Contains(LocationId place.Id)) then printfn "PLACE NOT VISITED %s %s" name place.Name
    for person in view.People do
        for kind, text in hidden do
            for note in person.Notes do
                if (plain note.Text).Contains text then printfn "NOTE %s p%d %s: %s [%s]" kind note.Page person.Name text name
