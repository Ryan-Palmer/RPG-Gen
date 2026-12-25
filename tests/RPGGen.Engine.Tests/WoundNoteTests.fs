/// A wound that a hero still carries is told to the Narrator now and then (#528, `BadWounds.toTell`, `Prompts.woundNote`).
module RPGGen.Engine.Tests.WoundNoteTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private note = "STILL HURT, from before this page: "

let private opening =
    FallenWordsTests.openingOf (Setup.opening Samples.compass |> Result.defaultWith (failwithf "%A"))

let private maxOf who = (Evolve.ofPages [ opening ]).Characters[who].Hp.Max

let private at who current =
    { Current = current
      Max = maxOf who
      Temp = 0 }

let private hurtTo who current = Damaged(who, maxOf who - current, Slashing, "a wolf's bite", at who current)

/// A page with these events, a fight's round or not.
let private page round number events =
    { NotebookPromptTests.blank number with
        Round = (if round then Some 1 else None)
        Events = events
        Narration = "The rain falls." }

/// The opening, a round on which Mira is bitten to `hp`, and `quiet` pages after it.
let private story hp quiet =
    opening
    :: page true 1 [ hurtTo miraId hp ]
    :: [ for number in 2 .. quiet + 1 -> page false number [] ]

let private toTell pages events =
    let after = Evolve.fold (Evolve.ofPages pages) events
    BadWounds.toTell pages events after |> Option.map _.Name

/// The Resolver's request and the Narrator's for a turn after `pages` on which the Resolver asks for `ops`.
let private requests ops pages =
    task {
        let act: PlannedAction =
            { Actor = bramId
              Intent = "Bram looks at the sea"
              Kind = NoRoll "ordinary" }

        let! played, resolve, narrate, _ =
            FallenWordsTests.turnOn ops pages "Bram looks at the sea." [ act ] ignore

        return played, resolve, narrate
    }

[<Tests>]
let tests =
    testList
        "a wound still carried (#528)"
        [ test "it is told on the first two pages after the hurt, then on every fifth" {
              let told =
                  [ for quiet in 0..15 do
                        if (toTell (story 1 quiet) []).IsSome then
                            quiet + 1 ]

              Expect.equal told [ 1; 2; 6; 11; 16 ] "the pages off the fight"
          }

          test "not on the page of the hurt, nor on one that heals, however little" {
              let pages = story 5 0
              Expect.isNone (toTell pages [ hurtTo miraId 1 ]) "the page of the hurt"
              Expect.isNone (toTell (story 1 0) [ Healed(miraId, 1, at miraId 2) ]) "healed, and still badly hurt"
              Expect.isSome (toTell (story 1 0) [ Healed(miraId, 0, at miraId 1) ]) "a cure that heals nothing"
          }

          test "a new hurt or a cure begins the count again" {
              let healed = page false 5 [ Healed(miraId, 1, at miraId 2) ]

              let told quiet =
                  toTell (story 1 3 @ [ healed ] @ [ for number in 6 .. quiet + 5 -> page false number [] ]) []

              Expect.equal [ for quiet in 0..3 -> (told quiet).IsSome ] [ true; true; false; false ] "from the cure on"
          }

          test "above a quarter, down, or unable to act: nothing" {
              Expect.isNone (toTell (story (maxOf miraId / 4 + 1) 0) []) "above a quarter"
              Expect.isNone (toTell (story 1 0 @ [ page false 2 [ LifeChanged(miraId, Down) ] ]) []) "down"
              Expect.isNone (toTell (story 1 0) [ ConditionAdded(miraId, Stunned, None) ]) "stunned"
          }

          test "of two, only the worse off, also when it is not their page" {
              let both = [ opening; page true 1 [ hurtTo miraId 1; hurtTo bramId 3 ] ]
              Expect.equal (toTell both []) (Some "Mira") "1 of 9 against 3 of 12"

              Expect.isNone (toTell both [ Healed(miraId, 1, at miraId 2) ]) "Mira's page tells of her cure"
              let quiet = both @ [ for number in 2..3 -> page false number [] ]
              Expect.isNone (toTell quiet []) "nor Bram on Mira's third page"
              Expect.equal (toTell quiet [ LifeChanged(miraId, Down) ]) None "Mira falls, and Bram is on his third"
          }

          test "each page of one hurt shows it in something else" {
              let world = Evolve.ofPages (story 1 0)
              let mira = world.Characters[miraId]
              let ways = [ for page in [ 1; 2; 6; 11; 16; 21 ] -> BadWounds.way (page + 1) mira ]
              Expect.equal (List.distinct ways).Length 6 "six ways"
              Expect.all ways _.Contains("Mira") "each names her"
          }

          test "the wound is where the page of the blow, or a later one, has put it" {
              let telling narration later =
                  let pages =
                      [ opening
                        { page true 1 [ hurtTo miraId 1 ] with
                            Narration = narration }
                        { page false 2 [] with
                            Narration = later } ]

                  let world = Evolve.ofPages pages
                  BadWounds.place pages world world.Characters[miraId]

              Expect.equal
                  (telling "The wolf tore at Mira's left shoulder. She fell." "")
                  (Some "left shoulder")
                  "the blow"

              Expect.equal (telling "Mira fell." "Blood ran down Mira's thigh.") (Some "thigh") "a later page"
              Expect.isNone (telling "The wolf bit Mira while Bram held his arm." "") "another hero in the sentence"
              Expect.isNone (telling "Mira bled from her arm and her thigh." "") "two places"
              Expect.isNone (telling "Mira put her shoulder to the door." "") "no wound"
          }

          testTask "the Narrator reads it, last; the Resolver does not" {
              let! _, (resolve: string), (narrate: string) = requests [] (story 1 0)
              Expect.stringContains narrate (note + "Mira, badly.") "the Narrator"
              Expect.stringEnds narrate "The wound gets no worse and no better here." "at the end"
              Expect.isFalse (resolve.Contains "STILL HURT") "not the Resolver"
          }

          testTask "no word against a cure on the page that heals" {
              let heal = Heal(miraId, "a healing draught", Light)
              let! (played: Page), _, (narrate: string) = requests [ heal ] (story 1 0)
              Expect.exists played.Events _.IsHealed "she is healed"
              Expect.isFalse (narrate.Contains "STILL HURT") "no note"
          }

          testTask "without a bad wound the request is as it was" {
              let! _, _, (whole: string) = requests [] [ opening ]
              let! _, _, (third: string) = requests [] (story 1 2)
              Expect.isFalse (whole.Contains "STILL HURT") "nobody is hurt"
              Expect.isFalse (third.Contains "STILL HURT") "the third page after"
          } ]
