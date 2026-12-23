// #356, offline and read-only: every named person a saved page made while a living non-player of the same name was
// somewhere else, with who made the first one (the arc's cast or not). One line per case, and totals.
// Usage: dotnet fsi copies.fsx [<first run stamp>] > out.txt   (build first)
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let since = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "2026"

let castOf (world: World) =
    [ yield! world.Arc |> Option.map _.Cast |> Option.defaultValue []
      for side in world.Sides do
          yield! side.Cast ]

let place (world: World) id =
    world.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue "?"

let casesOf run scenario seed (pages: Page list) =
    let step (world: World, met: Set<CharacterId>) (page: Page) =
        let after = Evolve.fold world (Evolve.pageEvents page)

        let cases =
            [ if page.Number > 0 then
                  for event in page.Events do
                      match event with
                      | CharacterCreated made when made.Kind = NonPlayer && Names.isNamedPerson made.Name ->
                          for earlier in world.Characters.Values do
                              if earlier.Kind = NonPlayer && Names.nameKey earlier.Name = Names.nameKey made.Name then
                                  let bound =
                                      castOf world
                                      |> List.exists (fun entry ->
                                          entry.Bound |> Option.exists (fun (entity, _) -> entity = EntityRef.Character earlier.Id))

                                  let near = earlier.Location = world.PartyLocation || earlier.Location = made.Location

                                  {| Run = run
                                     Story = $"{scenario}-s{seed}"
                                     Page = page.Number
                                     Made = made
                                     First = earlier
                                     Arc = bound
                                     Near = near
                                     Met = met.Contains earlier.Id
                                     FirstAt = place world earlier.Location
                                     MadeAt = place after made.Location
                                     Here = made.Location = after.PartyLocation |}
                      | _ -> () ]

        let withParty = World.present after |> List.map _.Id |> Set.ofList
        cases, (after, Set.union met withParty)

    pages |> List.mapFold step (Evolve.ofPages [], Set.empty) |> fst |> List.concat

let all =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName folder |> string
          let file = Path.Combine(folder, "pages.jsonl")

          if run >= since && File.Exists file then
              let saved =
                  File.ReadLines file
                  |> Seq.filter (fun line -> line.Trim() <> "")
                  |> Seq.map Json.deserialize<Scorecard.SavedPage>
                  |> Seq.choose Result.toOption
                  |> Seq.toList

              for (scenario, seed), story in saved |> List.groupBy (fun line -> line.Scenario, line.Seed) do
                  let pages = story |> List.map _.Page |> List.sortBy _.Number

                  match (try Some(casesOf run scenario seed pages) with _ -> None) with
                  | Some cases -> pages, cases
                  | None -> eprintfn "unread %s %s %d" run scenario seed ]

let cases = all |> List.collect snd

let made =
    all
    |> List.sumBy (fun (pages, _) ->
        pages
        |> List.filter (fun page -> page.Number > 0)
        |> List.sumBy (fun page ->
            page.Events
            |> List.filter (function
                | CharacterCreated made -> made.Kind = NonPlayer && Names.isNamedPerson made.Name
                | _ -> false)
            |> List.length))

let withArc = all |> List.filter (fun (pages, _) -> pages |> List.exists (fun page -> Evolve.pageEvents page |> List.exists _.IsArcDrafted))
printfn "stories %d (with an arc %d), pages %d, named people made after page 0: %d" all.Length withArc.Length (all |> List.sumBy (fst >> List.length)) made

for (arc, near, life), group in cases |> List.groupBy (fun case -> case.Arc, case.Near, case.First.Life = Dead) |> List.sortBy fst do
    printfn "arc=%b near=%b dead=%b: %d in %d stories" arc near life group.Length (group |> List.distinctBy (fun case -> case.Run, case.Story) |> List.length)

for case in cases |> List.filter (fun case -> not case.Near) do
    printfn
        "\n%s %s p%d arc=%b met=%b life=%A %s | first '%s' at %s (%A, %A): %s / %s\n   made '%s' at %s here=%b (%A, %A): %s / %s"
        case.Run case.Story case.Page case.Arc case.Met case.First.Life (Id.character case.First.Id) case.First.Name case.FirstAt case.First.Attitude case.First.StatBlock case.First.Concept case.First.Visual
        case.Made.Name case.MadeAt case.Here case.Made.Attitude case.Made.StatBlock case.Made.Concept case.Made.Visual

// ---------- the arc's own, closer: could they have come? ----------

let castMade =
    all
    |> List.sumBy (fun (pages, _) ->
        pages
        |> List.collect Evolve.pageEvents
        |> List.filter (function
            | CastBound(_, EntityRef.Character _, _) -> true
            | _ -> false)
        |> List.length)

printfn "\nBOUND arc people: %d" castMade

for pages, cases in all do
    for case in cases |> List.filter (fun case -> case.Arc) do
        let before = Evolve.ofPages (pages |> List.filter (fun page -> page.Number < case.Page))
        let after = Evolve.ofPages (pages |> List.filter (fun page -> page.Number <= case.Page))
        let page = pages |> List.find (fun page -> page.Number = case.Page)
        let first = before.Characters[case.First.Id]

        let rec hops (seen: Set<LocationId>) frontier count =
            if Set.contains case.Made.Location frontier then Some count
            elif Set.isEmpty frontier then None
            else
                let next =
                    frontier
                    |> Seq.collect (fun id -> after.Locations.TryFind id |> Option.map _.Exits |> Option.defaultValue [])
                    |> Seq.map _.To
                    |> Set.ofSeq

                hops (Set.union seen frontier) (Set.difference next (Set.union seen frontier)) (count + 1)

        let asked =
            page.Requested
            |> List.tryPick (function
                | CreateCharacter spec when Names.nameKey spec.Name = Names.nameKey first.Name -> Some spec
                | _ -> None)

        printfn
            "ARC %s %s p%d %s near=%b life=%A conditions=%A tags=%A hops=%A pronouns %A asked %A attitude %A asked %A carrying %A repaired=%b"
            case.Run case.Story case.Page first.Name case.Near first.Life (first.Conditions |> Map.toList |> List.map fst) (Set.toList first.Tags) (hops Set.empty (Set.singleton first.Location) 0)
            first.Pronouns (asked |> Option.bind _.Pronouns) first.Attitude (asked |> Option.map _.Attitude) (asked |> Option.map _.Carrying) page.Repaired
        printfn "   BEAT %s" page.Beat
