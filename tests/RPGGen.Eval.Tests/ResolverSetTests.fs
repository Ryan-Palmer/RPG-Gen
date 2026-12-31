/// The Resolver set's labels (docs/evals.md): what each label asks of the events and ops, the summary, and that every
/// label in the tracked sets is one the scorer knows.
module RPGGen.Eval.Tests.ResolverSetTests

open System.IO
open Microsoft.FSharp.Reflection
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private world = Fixtures.world "compass-beach"
let private hero = world.Characters[world.Party.Head]

let private other =
    world.Characters
    |> Map.toList
    |> List.map snd
    |> List.find (fun character -> character.Kind = NonPlayer)

let private anItem = world.Items |> Map.toList |> List.map snd |> List.head
let private place = world.Locations |> Map.toList |> List.map snd |> List.head
let private heroId = Id.character hero.Id
let private otherId = Id.character other.Id

let private damaged (character: Character) = Damaged(character.Id, 3, Slashing, "a cut", character.Hp)

let private hostile = { other with Attitude = Hostile }
let private friendly = { other with Attitude = Friendly }

let private quest = Fixtures.world "tam-nets" |> _.Quests |> Map.toList |> List.map snd |> List.head

/// Score a label with the same events as all events and as the ops' events, and no asked ops.
let private scored (label: string) (events: Event list) = ResolverSet.score label events events []

let private sets =
    [ "resolver"
      "resolver-confirm"
      "resolver-falls"
      "resolver-lost"
      "resolver-lost-blind"
      "resolver-conditions"
      "resolver-conditions-blind"
      "resolver-people"
      "resolver-people-blind"
      "resolver-spoken" ]

let private setPath (name: string) = Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json")

let private outcome
    (results: (string * bool) list)
    (rejected: int)
    (seconds: float)
    (error: string option)
    : ResolverSet.Outcome =
    { Item =
        { Fixture = "compass-beach"
          Input = "x"
          Actions = []
          Dice = []
          Labels = results |> List.map fst
          Told = None
          Gone = None }
      Repeat = 1
      Beat = ""
      Ops = []
      FirstOps = []
      SlipDropped = []
      Rejected = rejected
      Results = results
      Seconds = seconds
      MoveChecks = None
      MoveMade = None
      Error = error }

[<Tests>]
let tests =
    testList
        "resolver set"
        [ test "create and no-create look for the kind of thing created" {
              Expect.isTrue (scored "create:item" [ ItemCreated anItem ]) "item created"
              Expect.isFalse (scored "create:item" [ CharacterCreated other ]) "a character is not an item"
              Expect.isTrue (scored "create:character" [ CharacterCreated other ]) "character created"
              Expect.isTrue (scored "create:location" [ LocationCreated place ]) "location created"
              Expect.isFalse (scored "no-create:item" [ ItemCreated anItem ]) "no item wanted"
              Expect.isTrue (scored "no-create:character" [ ItemCreated anItem ]) "no character created"
              Expect.isFalse (scored "no-create:location" [ LocationCreated place ]) "no location wanted"
          }

          test "moved and not-moved read the party's move" {
              let moved = PartyMoved(place.Id, [ hero.Id ])
              Expect.isTrue (scored "moved" [ moved ]) "moved"
              Expect.isFalse (scored "moved" []) "stayed"
              Expect.isTrue (scored "not-moved" []) "stayed"
              Expect.isFalse (scored "not-moved" [ moved ]) "moved"
          }

          test "damage and no-damage read only the ops' events, not the rolls' events" {
              let fromRoll = [ damaged hero ]
              Expect.isFalse (ResolverSet.score $"damage:{heroId}" fromRoll [] []) "a roll's damage is not the ops'"
              Expect.isTrue (ResolverSet.score $"damage:{heroId}" [] fromRoll []) "the ops' damage"
              Expect.isFalse (scored $"damage:{otherId}" fromRoll) "someone else was hurt"
              Expect.isTrue (ResolverSet.score "no-damage" fromRoll [] []) "a roll's damage does not count"
              Expect.isFalse (ResolverSet.score "no-damage" [] fromRoll []) "the ops hurt someone"
          }

          test "made: someone is made, and everyone made has one of the pronouns" {
              let maker pronouns = CharacterCreated { other with Pronouns = Some pronouns }
              Expect.isTrue (scored "made:She" [ maker Pronouns.She ]) "she"
              Expect.isTrue (scored "made:They|She" [ maker Pronouns.She; maker Pronouns.They ]) "either"
              Expect.isFalse (scored "made:She" [ maker Pronouns.She; maker Pronouns.He ]) "one is he"
              Expect.isFalse (scored "made:She" [ CharacterCreated { other with Pronouns = None } ]) "none"
              Expect.isFalse (scored "made:She" []) "nobody made"
          }

          test "no-op names an op case the answer did not even ask for" {
              let asked = [ Damage(hero.Id, "a cut", Nuisance, Slashing); AddLore "old tale" ]
              Expect.isFalse (ResolverSet.score "no-op:Damage" [] [] asked) "Damage was asked"
              Expect.isTrue (ResolverSet.score "no-op:Heal" [] [] asked) "Heal was not"
              Expect.isTrue (ResolverSet.score "no-op:Damage" [] [] []) "nothing asked"
          }

          test "xp, pay and carried" {
              Expect.isTrue (scored "xp" [ XpGained(hero.Id, 50) ]) "xp"
              Expect.isFalse (scored "no-xp" [ XpGained(hero.Id, 50) ]) "no xp wanted"
              Expect.isTrue (scored "no-xp" []) "no xp"
              Expect.isTrue (scored $"pay:{heroId}" [ GoldChanged(hero.Id, -1) ]) "paid"
              Expect.isFalse (scored $"pay:{heroId}" [ GoldChanged(hero.Id, 1) ]) "received is not paying"
              Expect.isFalse (scored $"pay:{otherId}" [ GoldChanged(hero.Id, -1) ]) "someone else paid"

              let created = ItemCreated { anItem with Holder = HeldBy other.Id }
              Expect.isTrue (scored $"carried:{heroId}|{otherId}" [ created ]) "either of the two holds it"
              Expect.isFalse (scored $"carried:{heroId}" [ created ]) "not the hero"

              Expect.isTrue
                  (scored $"carried:{heroId}" [ ItemTransferred(anItem.Id, HeldBy hero.Id) ])
                  "handed to the hero"

              Expect.isFalse (scored $"carried:{heroId}" [ ItemCreated anItem ]) "lying where it was"
          }

          test "subdued: no longer Hostile, or a condition that stops a fight" {
              Expect.isTrue (scored $"subdued:{otherId}" [ AttitudeChanged(other.Id, Indifferent) ]) "calmed"
              Expect.isFalse (scored $"subdued:{otherId}" [ AttitudeChanged(other.Id, Hostile) ]) "still hostile"
              Expect.isTrue (scored $"subdued:{otherId}" [ ConditionAdded(other.Id, Frightened, None) ]) "frightened"
              Expect.isFalse (scored $"subdued:{otherId}" [ ConditionAdded(other.Id, Prone, None) ]) "prone is not"
              Expect.isFalse (scored $"subdued:{otherId}" [ ConditionAdded(hero.Id, Frightened, None) ]) "other one"
          }

          test "condition and no-condition read what the ops gave, not the dice (#281)" {
              let poisoned = [ ConditionAdded(hero.Id, Poisoned, None) ]
              let either = $"{heroId}:Poisoned|Frightened"
              Expect.isTrue (scored $"condition:{either}" poisoned) "given"
              Expect.isFalse (scored $"no-condition:{either}" poisoned) "given"
              Expect.isFalse (scored $"condition:{heroId}:Frightened" poisoned) "another condition"
              Expect.isTrue (scored $"no-condition:{otherId}:Poisoned" poisoned) "another character"
              Expect.isFalse (ResolverSet.score $"condition:{either}" poisoned [] []) "the dice's"
          }

          test "lost, destroyed and kept read where the ops left an item (#284)" {
              let rope = ItemId "rope"
              let place = LocationId "beach"
              let left = [ ItemTransferred(rope, InLocation place) ]
              let handed = [ ItemTransferred(rope, HeldBy hero.Id) ]
              let gone = [ ItemDestroyed(rope, "burned") ]
              Expect.isTrue (scored "lost:rope" left) "left in a place"
              Expect.isTrue (scored "lost:rope" gone) "gone for good"
              Expect.isFalse (scored "lost:rope" handed) "handed to somebody"
              Expect.isFalse (scored "lost:lamp" left) "another item"
              Expect.isTrue (scored "destroyed:rope" gone) "gone for good"
              Expect.isFalse (scored "destroyed:rope" left) "only left"
              Expect.isTrue (scored "kept:rope" []) "untouched"
              Expect.isFalse (scored "kept:rope" left) "left in a place"
              Expect.isFalse (scored "kept:rope" gone) "gone for good"
          }

          test "hostile-created and no-hostile-created read the created character's attitude" {
              Expect.isTrue (scored "hostile-created" [ CharacterCreated hostile ]) "hostile"
              Expect.isFalse (scored "hostile-created" [ CharacterCreated friendly ]) "friendly"
              Expect.isTrue (scored "no-hostile-created" [ CharacterCreated friendly ]) "friendly"
              Expect.isFalse (scored "no-hostile-created" [ CharacterCreated hostile ]) "hostile"
          }

          test "quest and quest-ended (completed, not failed)" {
              Expect.isTrue (scored "quest" [ QuestStarted quest ]) "started"
              Expect.isFalse (scored "quest" []) "none"
              Expect.isTrue (scored "quest-ended" [ QuestEnded(quest.Id, Completed "done") ]) "completed"
              Expect.isFalse (scored "quest-ended" [ QuestEnded(quest.Id, Failed "lost") ]) "failed is not ended"
          }

          test "an unknown label throws" { Expect.throws (fun () -> scored "teleported" [] |> ignore) "unknown" }

          test "every label in the tracked sets is one the scorer knows, and every no-op names an op case" {
              let cases = FSharpType.GetUnionCases typeof<Op> |> Array.map _.Name |> Set.ofArray

              for name in sets do
                  let items = ResolverSet.load (setPath name)
                  Expect.isNonEmpty items $"{name} has items"

                  for item in items do
                      // The mishaps of the lost set have none: a blind reader says what their words tell (#284).
                      if name <> "resolver-lost" then
                          Expect.isNonEmpty item.Labels $"{name}: {item.Input} has labels"

                      for label in item.Labels do
                          Expect.isTrue
                              (try
                                  ResolverSet.score label [] [] [] |> ignore
                                  true
                               with _ ->
                                   false)
                              $"{name}: '{label}' is known"

                          match label.Split ':' with
                          | [| "no-op"; case |] -> Expect.isTrue (cases.Contains case) $"{name}: {case} is an op case"
                          | _ -> ()
          }

          test "the set names: main, confirm and falls; anything else is an error" {
              Expect.equal (ResolverSet.setName None) (Ok "resolver") "main"
              Expect.equal (ResolverSet.setName (Some "confirm")) (Ok "resolver-confirm") "confirm"
              Expect.equal (ResolverSet.setName (Some "falls")) (Ok "resolver-falls") "falls"
              Expect.equal (ResolverSet.setName (Some "lost")) (Ok "resolver-lost") "lost (#284)"
              Expect.equal (ResolverSet.setName (Some "people")) (Ok "resolver-people") "people"
              Expect.equal (ResolverSet.setName (Some "people-blind")) (Ok "resolver-people-blind") "people, unseen"
              Expect.equal (ResolverSet.setName (Some "conditions")) (Ok "resolver-conditions") "conditions (#281)"

              Expect.equal
                  (ResolverSet.setName (Some "conditions-blind"))
                  (Ok "resolver-conditions-blind")
                  "conditions, blind"

              Expect.isError (ResolverSet.setName (Some "dev")) "unknown"
          }

          test "summarise pools every label, groups by label kind, and counts errors and rejected ops" {
              let summary =
                  ResolverSet.summarise
                      [ outcome [ "damage:mira", true; "no-op:Heal", true ] 1 2.0 None
                        outcome [ "damage:tam", false; "moved", true ] 0 4.0 None
                        outcome [] 2 9.0 (Some "timeout") ]

              Expect.equal (summary.Accuracy.Hits, summary.Accuracy.Of) (3, 4) "3 of 4 labels"

              Expect.equal
                  (summary.ByLabel |> List.map (fun (kind, ratio) -> kind, (ratio.Hits, ratio.Of)))
                  [ "damage", (1, 2); "no-op", (1, 1); "moved", (1, 1) ]
                  "by kind, in first-seen order"

              Expect.equal summary.Errors 1 "one error"
              Expect.equal summary.RejectedOps 3 "rejected ops summed"
              Expect.equal summary.MedianSeconds 4.0 "median seconds"
          } ]
