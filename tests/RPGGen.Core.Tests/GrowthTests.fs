/// What a hero earns and what a new level brings, as the page is told of it (docs/design/growth-read.md).
module RPGGen.Core.Tests.GrowthTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, bramId = CharacterId "mira", CharacterId "bram"

[<Tests>]
let tests =
    testList
        "what a hero becomes"
        [ test "a danger's foe that code sends off pays once, for a won roll alone" {
              let wolf = world.Characters.Values |> Seq.find (fun one -> one.StatBlock = Some "wolf")

              let facing =
                  Evolve.fold world [ CharacterMoved(wolf.Id, world.PartyLocation); AttitudeChanged(wolf.Id, Hostile) ]

              let elsewhere = facing.Locations.Keys |> Seq.find ((<>) facing.PartyLocation)

              let roll won : RollResult =
                  Checked(
                      bramId,
                      SkillCheck Intimidation,
                      12,
                      { Faces = [ 15 ]
                        Kept = 15
                        Modifier = 0
                        Total = 15
                        Advantage = Normal },
                      won
                  )

              let paid world reason how rolls =
                  Rulings.sentOff world reason [ wolf.Id, how ] rolls
                  |> List.sumBy (function
                      | XpGained(_, amount) -> amount
                      | _ -> 0)

              let won, before, hidden = Dangers.Reason.Won, Dangers.Reason.Before, Dangers.Reason.Hidden

              for how in [ Dangers.Yields.Goes elsewhere; Dangers.Yields.StandsDown; Dangers.Yields.HangsBack ] do
                  Expect.equal (paid facing won how [ roll true ]) 50 $"{how}: 25 for each"

              let goes = Dangers.Yields.Goes elsewhere
              Expect.equal (paid facing won goes []) 0 "it obeyed, and nobody rolled"
              Expect.equal (paid facing before goes [ roll true ]) 0 "it gives way for the page before"
              Expect.equal (paid facing hidden (Dangers.Yields.LosesThem elsewhere) [ roll true ]) 0 "they hid from it"
              Expect.equal (paid facing won Dangers.Yields.HoldsBack [ roll true ]) 0 "it is still in their way"

              let after = Evolve.fold facing (Rulings.sentOff facing won [ wolf.Id, goes ] [ roll true ])
              Expect.equal after.Characters[wolf.Id].Location elsewhere "it is gone"
              Expect.equal (paid after won Dangers.Yields.StandsDown [ roll true ]) 0 "paid for once"
          }

          test "the storyteller hears what a level brings, in words and not in numbers" {
              let mira = world.Characters[miraId]

              let wizard =
                  { mira with
                      Class = Some "wizard"
                      Level = 1
                      Xp = 0
                      Spells = Spellcasting.prepared "wizard" 1 }

              let before =
                  { world with
                      Characters = world.Characters.Add(miraId, wizard) }

              let at xp = (Evolve.fold before (Xp.gained before wizard xp)).Characters[miraId]
              Expect.equal (Powers.growth wizard wizard) [] "nothing new"

              let raised =
                  { wizard with
                      Improved = Some [ Dexterity; Constitution; Dexterity ] }

              Expect.equal (Powers.growth wizard raised) [ "quicker and surer of hand"; "tougher" ] "each once"

              let third = Powers.growth wizard (at Srd.xpForLevel[2]) |> List.exactlyOne
              Expect.stringStarts third "now knows the spells " "what they learned"
              Expect.isFalse (third |> Seq.exists System.Char.IsDigit) "no numbers"
          }

          test "the same 'each' sum is a paid reward though a hero has died (#430)" {
              let tam = CharacterId "old-tam"

              let quest =
                  QuestStarted
                      { Id = QuestId "nets"
                        Title = "The Nets"
                        Goal = "Carry the nets for Old Tam, 10 gold each"
                        Notes = []
                        Status = Active }

              let third =
                  { world.Characters[bramId] with
                      Id = CharacterId "hild"
                      Name = "Hild" }

              let start = Evolve.fold world [ quest; CharacterCreated third; LifeChanged(miraId, Dead) ]

              let paid =
                  fst (
                      apply
                          start
                          [ PromiseReward(tam, 20, None, "carrying his nets")
                            PayPromise(PromiseId "old-tam-1", bramId, 20, []) ]
                  )

              Expect.isNonEmpty (PaidAgain.asked paid [ ChangeGold(bramId, 20) ]) "20 for the two who live"
          } ]
