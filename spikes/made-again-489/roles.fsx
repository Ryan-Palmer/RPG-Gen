// #489, offline: on how many saved turn pages the storyteller's state shows the Concept of somebody whom the arc's cast describes in
// the same words, whose Concepts this build keeps from it that are no copy, and the looks that repeat a role. No model.
// Build first; run it on the build before the change too. Pages that replays copy count once.
//   dotnet fsi spikes/made-again-489/roles.fsx <runs folder> <first day, yyyymmdd>
#load "../story-bugs/saved.fsx"

open RPGGen.Core
open RPGGen.Engine

let runs, since = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let words (text: string) =
    Pacing.words (text.Replace("-", " "))
    |> Array.filter (fun word -> word.Length > 2 && not (Pacing.stopWords.Contains word))
    |> Set.ofArray

let castOf (world: World) =
    (world.Arc |> Option.map _.Cast |> Option.defaultValue []) @ (world.Sides |> List.collect _.Cast)
    |> List.filter (fun entry -> StoryArc.canAct entry.Kind)

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> run.CompareTo since >= 0)
    |> Seq.toList
    |> List.collect Saved.turns
    |> List.distinctBy (fun turn -> turn.Page.Narration)

let rows =
    [ for turn in turns do
          let roles = castOf turn.Before |> List.map (fun entry -> entry, words entry.Role)
          // As play writes the page: its own events folded in, its plot step not run yet.
          let after = Evolve.fold turn.Before turn.Page.Events
          let seen = PlayersView.seenOn turn.Earlier turn.Page.Events "" after
          let slice = lazy (Slice.playersSlice seen turn.Earlier)

          for person in World.present after do
              if
                  person.Kind = NonPlayer
                  && not (List.contains person.Id after.Party)
                  && (StoryArc.given after person.Name).IsNone
              then
                  let concept = words person.Concept
                  let own = roles |> List.tryFind (fun (entry, _) -> StoryArc.sameName entry.Name person.Name)

                  let copied =
                      roles |> List.exists (fun (_, role) -> not role.IsEmpty && role.IsSubsetOf concept)
                      || own |> Option.exists (fun (_, role) -> not concept.IsEmpty && concept.IsSubsetOf role)

                  // Somebody the reviser took up: the entry's role was written from their Concept, so it is no secret.
                  let first = turn.Earlier |> List.tryFind (fun page -> page.Events |> List.exists (function CharacterCreated made -> made.Id = person.Id | _ -> false))

                  let takenUp =
                      own |> Option.bind (fst >> _.Bound) |> Option.exists (fun (_, page) ->
                          first |> Option.exists (fun made -> made.Number < page))
                      && own |> Option.exists (fun (entry, _) -> StoryArc.nameWords entry.Role = StoryArc.nameWords person.Concept)

                  {| Turn = turn
                     Look = seen.World.Characters[person.Id].Description
                     Person = person
                     Role = own |> Option.map (fun (entry, _) -> entry.Role)
                     Copied = copied
                     TakenUp = takenUp
                     Kept = seen.ArcMade.Contains(EntityRef.Character person.Id)
                     Shown = copied && slice.Value.Contains $": {person.Concept}; " |} ]

let shown = rows |> List.filter _.Shown
let pages rows = rows |> List.distinctBy (fun (row: {| Turn: Saved.Turn; Look: string; Person: Character; Role: string option; Copied: bool; TakenUp: bool; Kept: bool; Shown: bool |}) -> row.Turn.Page.Narration) |> List.length
let people rows = rows |> List.distinctBy (fun (row: {| Turn: Saved.Turn; Look: string; Person: Character; Role: string option; Copied: bool; TakenUp: bool; Kept: bool; Shown: bool |}) -> row.Person.Name, row.Person.Concept, row.Person.Visual)
printfn $"{turns.Length} different turn pages; a role shown on {pages shown}, of {(people shown).Length} people; of these taken up from the story {(people (shown |> List.filter _.TakenUp)).Length}"

for row in people shown do
    printfn $"""  shown{(if row.TakenUp then " (taken up)" else "")}: {row.Turn.Run} {row.Turn.Story} p{row.Turn.Page.Number} {row.Person.Name}: {row.Person.Concept} | {row.Role |> Option.defaultValue "another's role"}"""

let kept = rows |> List.filter (fun row -> row.Kept && not row.Copied)
printfn $"kept from the storyteller though no copy: {(people kept).Length} people on {pages kept} pages"

for row in people kept do
    printfn $"""  kept: {row.Turn.Run} {row.Turn.Story} {row.Person.Name}: {row.Person.Concept} | {row.Role |> Option.defaultValue "-"}"""

let looks =
    [ for turn in turns do
          for op in turn.Page.Requested do
              match op with
              | CreateCharacter spec ->
                  match castOf turn.Before |> List.tryFind (fun entry -> entry.Bound.IsNone && StoryArc.sameName entry.Name spec.Name) with
                  | Some entry -> entry.Role, spec
                  | None -> ()
              | _ -> () ]

let nameWords = StoryArc.nameWords >> String.concat " "
let says (role: string) (text: string) = (nameWords text).Contains(nameWords role)
printfn $"{looks.Length} people brought in: the look repeats the role for {looks |> List.filter (fun (role, spec) -> says role spec.Description) |> List.length}, the picture's look too for {looks |> List.filter (fun (role, spec) -> says role spec.Visual) |> List.length}"

// The line the storyteller reads of a cast member who stands here, Concept aside: does what is left still hold every word of the role?
let looksTelling =
    rows |> List.filter (fun row ->
        not row.TakenUp
        && row.Role |> Option.exists (fun role ->
            let role = words role
            role.Count >= 3 && role.IsSubsetOf(words (row.Person.Name + " " + row.Look))))

printfn $"a look holds every word of the role on {pages looksTelling} pages, of {(people looksTelling).Length} people"

for row in people looksTelling do
    printfn $"""  look: {row.Turn.Run} {row.Turn.Story} p{row.Turn.Page.Number} {row.Person.Name}: {row.Look} | {row.Role |> Option.defaultValue "-"}"""
