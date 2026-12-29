/// Our lands as places to begin (docs/design/somewhere-new.md): each is a whole opening, and no two pairs of heroes are alike.
module RPGGen.Engine.Tests.LandsTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private lands = Lands.openings |> Map.toList
let private heroes = lands |> List.collect (fun (_, spec) -> spec.Party)
let private tales = Samples.ready |> Map.toList |> List.map snd

let private distinct words name = Expect.equal (words |> List.distinct |> List.length) (List.length words) name

[<Tests>]
let tests =
    testList
        "our lands as places to begin"
        [ test "each opens by the rules, with two heroes, and three places that its start tells of" {
              for id, spec in lands do
                  Expect.isOk (Setup.opening spec) id
                  Expect.equal spec.Party.Length 2 id
                  Expect.equal spec.Nearby.Length 3 id

                  let told = spec.StartDescription.ToLowerInvariant()

                  for place in spec.Nearby do
                      let name = place.Name.ToLowerInvariant()
                      let name = if name.StartsWith "the " then name.Substring 4 else name
                      Expect.stringContains told name $"{id}: {place.Name}"
          }

          test "each keeps to the lengths that a written world has" {
              for id, spec in lands do
                  let lines =
                      [ spec.StartDescription; spec.StartVisual; spec.Bible.Magic; spec.Bible.Limits ]
                      @ (spec.Party |> List.collect (fun hero -> [ hero.Concept; hero.Visual ]))
                      @ (spec.Nearby |> List.collect (fun place -> [ place.Description; place.Visual ]))

                  for line in lines do
                      Expect.isLessThanOrEqual line.Length Creation.maxLine $"{id}: {line}"

                  Expect.isLessThanOrEqual spec.Bible.Title.Length Creation.maxTitle id
          }

          test "titles and heroes are told apart, the tales' too: the shelf is read by the world's title" {
              distinct ((List.map snd lands @ tales) |> List.map (fun spec -> Slug.ofName spec.Bible.Title)) "titles"

              distinct
                  (heroes @ (tales |> List.collect _.Party) |> List.map (fun hero -> Slug.ofName hero.Name))
                  "names"
          }

          test "heroes of all kinds, and no two pairs with the same two classes" {
              distinct (lands |> List.map (fun (_, spec) -> spec.Party |> List.map _.Class |> List.sort)) "pairs"

              for classData in Srd.classes do
                  let share = heroes |> List.filter (fun hero -> hero.Class = classData.Key) |> List.length
                  Expect.isTrue (share = 2 || share = 3) $"{classData.Key}: {share}"

              for pronouns in [ Pronouns.She; Pronouns.He; Pronouns.They ] do
                  let share = heroes |> List.filter (fun hero -> hero.Pronouns = Some pronouns) |> List.length
                  Expect.isTrue (share = 10 || share = 11) $"{pronouns}: {share}"

              for id, spec in lands do
                  distinct (spec.Party |> List.map _.Pronouns) id
          }

          test "a third live there, a third have just come, a third sit in an inn or a market" {
              Expect.equal (Lands.starts |> List.map (snd >> List.length)) [ 6; 5; 5 ] "6, 5 and 5"
              Expect.equal Lands.openings.Count 16 "no Id twice"
          }

          test "the lands beside each other: ours, by a march of 2 to 5 days, and from each a second and a third (#365)" {
              let pairs = Tables.Neighbours.neighbours |> List.map (fun row -> row.One, row.Other)
              distinct (pairs |> List.map (fun (one, other) -> Set.ofList [ one; other ])) "no pair twice"

              let beside id =
                  pairs
                  |> List.choose (fun (one, other) ->
                      if one = id then Some other
                      elif other = id then Some one
                      else None)

              for row in Tables.Neighbours.neighbours do
                  Expect.notEqual row.One row.Other row.One
                  Expect.isTrue (Lands.openings.ContainsKey row.One && Lands.openings.ContainsKey row.Other) row.Why
                  Expect.isTrue (row.Days >= 2 && row.Days <= 5) row.Why
                  Expect.isTrue (row.Why.EndsWith '.' && row.Why.Length <= 140) row.Why

              for id, _ in lands do
                  let onward = beside id |> List.collect beside |> List.filter ((<>) id)
                  Expect.isNonEmpty onward $"{id}: no third land"
          }

          test "a surprise is a land not told yet, and when all are told, the one told longest ago" {
              let title key = Lands.openings[key].Bible.Title

              let draw seed told =
                  Lands.draw (Rng.seeded seed) told (lands |> List.map (fun (key, spec) -> key, spec.Bible.Title))

              let first = [ for seed in 1UL .. 200UL -> draw seed [] ]
              Expect.equal (first |> List.distinct |> List.length) 16 "any of them"

              let all = lands |> List.map (fst >> title)

              for left in lands |> List.map fst do
                  let told = all |> List.filter ((<>) (title left))
                  Expect.equal (draw 7UL told) left "the only one left"

              // Newest first: a land told twice counts from its last telling.
              let told = [ all[3]; "The Silver Compass"; yield! all ]
              Expect.equal (title (draw 7UL told)) (List.last all) "the oldest"
              Expect.equal (title (draw 7UL (told @ [ List.last all; all[3] ]))) (List.last all) "by its last telling"
          } ]
