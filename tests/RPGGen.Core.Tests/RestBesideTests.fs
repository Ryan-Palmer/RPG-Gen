/// Rests that do not happen (#587): beside a foe the players have just read of, and one that the words do not tell.
module RPGGen.Core.Tests.RestBesideTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"

let private withWolf = Evolve.fold world [ AttitudeChanged(wolfId, Hostile) ]

let private read (narration: string) : Page list =
    [ { NotebookTests.blank with
          Number = 1
          Narration = narration } ]

let private near = read "Up the beach a wolf stands stiff and watchful."

let private sleep =
    { Actor = miraId
      Intent = "sleeps"
      Kind = TakeRest LongRest }

let private rests (actions: PlannedAction list) = actions |> List.exists _.Kind.IsTakeRest

/// The rest stands with no foe to ask about.
let private stands pages current = (RestBeside.asked pages current [ sleep ]).IsNone

[<Tests>]
let tests =
    testList
        "rests that do not happen (#587)"
        [ test "a rest beside a foe who stands on the page just read is asked about" {
              let asked = RestBeside.asked near withWolf [ sleep ] |> Option.map (fst >> _.Id)
              Expect.equal asked (Some wolfId) "the wolf"

              let odds yes = Some(Map [ "YES", yes; "NO", 1.0 - yes ])
              Expect.isTrue (RestBeside.isBarred [ odds 0.95; odds 0.93 ]) "clear"
              Expect.isFalse (RestBeside.isBarred [ odds 0.95; odds 0.7 ]) "not sure"
              Expect.isFalse (RestBeside.isBarred [ odds 0.95; None ]) "missing"
          }

          test "a foe whom the notebook has threatening the party is asked about, whatever the page calls it (#582)" {
              let unnamed = read "Something grey comes down the beach, low and slow."

              let threatened =
                  { withWolf with
                      Notebook.Danger =
                          Some
                              { Foe = wolfId
                                Stage = DangerStage.Warned 1 } }

              Expect.isTrue (stands unnamed withWolf) "no danger: the page alone tells"
              Expect.isFalse (stands unnamed threatened) "a danger"

              // Badly hurt, they may rest: it waits for them (real-dangers.md section 18).
              let worn =
                  { threatened with
                      Characters =
                          threatened.Characters
                          |> Map.map (fun _ one ->
                              if one.Kind = PlayerCharacter then
                                  { one with
                                      Hp = { one.Hp with Current = 1 } }
                              else
                                  one) }

              Expect.isTrue (stands unnamed worn) "it waits"
              Expect.isTrue (stands near worn) "also where the page names it"

              // One whom the page names is asked about first.
              let another = CharacterId "a-rat"

              // Two weak foes: a danger stands only while the fight would be fair.
              let weak =
                  { threatened.Characters[wolfId] with
                      StatBlock = Some "commoner" }

              let two =
                  { threatened with
                      Characters =
                          threatened.Characters.Add(wolfId, weak).Add(another, { weak with Id = another; Name = "Rat" })
                      Notebook.Danger =
                          Some
                              { Foe = another
                                Stage = DangerStage.Warned 1 } }

              let asked pages = RestBeside.asked pages two [ sleep ] |> Option.map (fst >> _.Id)
              Expect.equal (asked unnamed) (Some another) "the danger, when the page names nobody"
              Expect.equal (asked near) (Some wolfId) "the one on the page"
          }

          test "a foe that came on the page just read is on it by whatever name (the second seam hunt)" {
              let page = List.exactlyOne (read "A massive shape of matted fur lunges out of the rain.")

              let come =
                  [ { page with
                        Events = [ CharacterCreated withWolf.Characters[wolfId] ] } ]

              Expect.isFalse (stands come withWolf) "it has only now come"
              Expect.isTrue (stands (come @ read "Rain falls on the empty beach.") withWolf) "a page ago"
          }

          test "nothing is asked: no foe, one not on the page, one who cannot attack, and a roll that may deal with it" {
              Expect.isTrue (stands near world) "no foe"
              Expect.isTrue (stands (read "Rain falls on the empty beach.") withWolf) "left behind by play"

              for name, change in
                  [ "a friend", AttitudeChanged(wolfId, Friendly)
                    "dead", LifeChanged(wolfId, Dead)
                    "out cold", ConditionAdded(wolfId, Unconscious, None)
                    "elsewhere", CharacterMoved(wolfId, LocationId "ledge-cave") ] do
                  Expect.isTrue (stands near (Evolve.fold withWolf [ change ])) name

              let drives =
                  { Actor = bramId
                    Intent = "drives it off"
                    Kind = Check("drive it off", SkillCheck Intimidation, Medium, Normal, None) }

              Expect.isNone (RestBeside.asked near withWolf [ drives; sleep ]) "a roll first"

              let obeys =
                  { drives with
                      Kind = NoRoll Dangers.ObeyedReason }

              Expect.isNone (RestBeside.asked near withWolf [ obeys; sleep ]) "they did what it asked (#492)"
          }

          test "a watch or a look for a dry spot deals with no foe: the rest is asked about" {
              let looks skill against =
                  { Actor = bramId
                    Intent = "looks"
                    Kind = Check("look", SkillCheck skill, Medium, Normal, against) }

              for name, look in
                  [ "a dry spot", looks Perception None
                    "a watch for the wolf itself", looks Perception (Some(ObstacleId "wolf"))
                    "a camp", looks Survival None ] do
                  Expect.isSome (RestBeside.asked near withWolf [ look; sleep ]) name

              for name, act in
                  [ "calms it", looks AnimalHandling (Some(ObstacleId "wolf")); "slips away", looks Stealth None ] do
                  Expect.isNone (RestBeside.asked near withWolf [ act; sleep ]) name
          }

          test "the other acts of the line stand" {
              let look =
                  { Actor = bramId
                    Intent = "keeps watch"
                    Kind = NoRoll "easy" }

              Expect.equal
                  (RestBeside.refuse withWolf.Characters[wolfId] [ look; sleep ] |> List.map _.Kind.IsImpossible)
                  [ false; true ]
                  "the watch"
          }

          test "a rest that no word tells goes only on a clear no" {
              let told = "Bram stands in the last light of the sun and feels his wound close."
              Expect.isFalse (RestBeside.unsaid true told [ sleep ] |> rests) "told"
              Expect.isTrue (RestBeside.unsaid false told [ sleep ] |> rests) "not sure"
              Expect.isTrue (RestBeside.unsaid true "We sleep a while." [ sleep ] |> rests) "a word of rest"
              let odds no = Some(Map [ "LONG", 0.0; "SHORT", 1.0 - no; "NO", no ])
              Expect.isTrue (Mechanics.restDenied [ odds 0.9; odds 0.95; odds 1.0 ]) "every order"
              Expect.isFalse (Mechanics.restDenied [ odds 0.9; odds 0.5; odds 1.0 ]) "one is unsure"
              Expect.isFalse (Mechanics.restDenied [ odds 0.9; None ]) "missing"
          } ]
