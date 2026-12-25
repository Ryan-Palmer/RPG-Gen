/// #530: a `Heal` the Resolver writes for a hero needs something behind it (`Heals`): a potion used up, a won Medicine
/// check, or somebody here who tends them for nothing, once a day.
module RPGGen.Core.Tests.HealsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private tamId = CharacterId "old-tam"

let private hurt who (current: World) =
    let hero = current.Characters[who]

    { current with
        Characters =
            current.Characters.Add(
                who,
                { hero with
                    Hp = { hero.Hp with Current = 1 } }
            ) }

let private hurtBram = world |> hurt bramId
let private hurtBoth = hurtBram |> hurt miraId

let private rolled skill success =
    Checked(
        miraId,
        SkillCheck skill,
        10,
        { Faces = [ 10 ]
          Kept = 10
          Modifier = 0
          Total = 10
          Advantage = Normal },
        success
    )

let private medicine = rolled Medicine true

/// Every die shows 3: 1d4 heals 3, a Potion of Healing 8.
let private play inFight pages rolls (before: World) ops =
    let denials: Denials.Denials option =
        if inFight then
            None
        else
            Some
                { Denials.ofPage before [] with
                    Won = not (List.isEmpty rolls) }

    let context =
        { ctx (List.replicate 12 3) with
            Denials = denials
            RoundPage = inFight
            Healing = Some(Heals.ofPage before pages rolls [] denials) }

    let after, events, rejected = Decide.applyOps context before ops

    after,
    events
    |> List.choose (function
        | Healed(who, amount, _) -> Some(who, amount)
        | _ -> None),
    rejected

let private heals pages rolls before ops =
    let _, healed, rejected = play false pages rolls before ops
    healed, rejected

let private refusedFor (words: string) (healed, rejected: Rejection list) =
    Expect.isEmpty healed "nobody is healed"

    match rejected |> List.filter _.Op.IsHeal with
    | [ refused ] ->
        Expect.stringContains (List.last refused.Errors) words "the reason"
        Expect.isTrue (refused.Errors |> List.exists Denials.isDenial) "a denial"
    | other -> failtestf "expected one Heal refused, got %A" other

let private scratch = Heal(bramId, "it was only a scratch", Full)
let private byTam = Heal(bramId, "Old Tam binds the cut", Light)

let private potion holder =
    apply
        hurtBram
        [ CreateItem
              { Name = "Potion of Healing"
                Description = "a red vial"
                Category = ItemCategory.Gear
                SrdKey = None
                Worth = None
                Destination = Destination holder
                Quantity = 1 } ]
    |> fst

let private potionId = ItemId "potion-of-healing"

/// A saved page with these ops accepted, `minutes` long.
let private saved number minutes rolls ops : Page =
    { Number = number
      Input = ""
      Actions = []
      Rolls = rolls
      Round = None
      Defaulted = None
      Requested = ops
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = [ TimeAdvanced minutes ]
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

[<Tests>]
let tests =
    testList
        "what a Heal must have behind it (#530)"
        [ test "words alone heal nobody, in a fight or out of one" {
              for reason in
                  [ "it was only a scratch"; "the glow of the spilled ale"; "Mira's gentle care"; "Cure Wounds" ] do
                  heals [] [] hurtBram [ Heal(bramId, reason, Full) ] |> refusedFor "nothing on this page heals Bram"

              let _, healed, rejected = play true [] [] hurtBram [ scratch ]
              refusedFor "nothing on this page heals Bram" (healed, rejected)
          }

          test "a won Medicine check heals 1d4, whatever size was written, in a fight too" {
              for size in [ Light; Greater; Full ] do
                  for inFight in [ false; true ] do
                      let _, healed, rejected =
                          play inFight [] [ medicine ] hurtBram [ Heal(bramId, "Mira binds the wound", size) ]

                      Expect.isEmpty rejected "accepted"
                      Expect.equal healed [ bramId, 3 ] $"%A{size}"
          }

          test "another won roll, or a lost Medicine check, does not" {
              for roll in [ rolled Investigation true; rolled Medicine false ] do
                  heals [] [ roll ] hurtBram [ scratch ] |> refusedFor "nothing on this page"
          }

          test "one check heals one hero, and a hero is healed once on a page" {
              let mira = Heal(miraId, "bound up", Light)
              let healed, rejected = heals [] [ medicine ] hurtBoth [ scratch; mira ]
              Expect.equal healed [ bramId, 3 ] "the first"
              Expect.equal (rejected |> List.map _.Op) [ mira ] "the second has no check"

              let healed, rejected = heals [] [ medicine; medicine ] hurtBoth [ scratch; mira ]
              Expect.isEmpty rejected "two checks"
              Expect.equal healed [ bramId, 3; miraId, 3 ] "two heroes"

              let healed, rejected = heals [] [ medicine; medicine ] hurtBram [ scratch; scratch ]
              Expect.equal healed [ bramId, 3 ] "once"
              Expect.stringContains rejected.Head.Errors.Head "healed on this page already" "the reason"
          }

          test "a hero's potion heals another by its own dice, written before the Heal or after" {
              let pour = DestroyItem(potionId, "poured into Bram")
              let heal = Heal(bramId, "Mira's potion", Full)

              for ops in [ [ pour; heal ]; [ heal; pour ] ] do
                  let healed, rejected = heals [] [] (potion "mira") ops
                  Expect.isEmpty rejected "accepted"
                  Expect.equal healed [ bramId, 8 ] "2d4+2"
          }

          test "a potion not used up, or not the party's, heals nobody; one potion heals one" {
              let pour = DestroyItem(potionId, "poured")
              let heal = Heal(bramId, "a potion", Light)
              heals [] [] (potion "mira") [ heal ] |> refusedFor "its DestroyItem"
              heals [] [] (potion "old-tam") [ pour; heal ] |> refusedFor "nothing on this page"

              let both = potion "mira" |> hurt miraId
              let healed, rejected = heals [] [] both [ pour; heal; Heal(miraId, "a potion", Light) ]
              Expect.equal healed [ bramId, 8 ] "Bram"
              Expect.equal rejected.Length 1 "none is left for Mira"
          }

          test "somebody here tends a hero for nothing: 1d4, once a hero and day" {
              let healed, rejected = heals [] [] hurtBram [ byTam ]
              Expect.isEmpty rejected "accepted"
              Expect.equal healed [ bramId, 3 ] "1d4"

              // The fixture's clock stands at 17:40.
              heals [ saved 1 10 [] [ byTam ] ] [] hurtBram [ byTam ] |> refusedFor "today already"

              let another = saved 1 10 [] [ Heal(miraId, "Old Tam's care", Light) ]
              Expect.isEmpty (heals [ another ] [] hurtBram [ byTam ] |> snd) "Mira's care is not his"

              let nextDay =
                  { hurtBram with
                      Clock = GameTime(World.minutes hurtBram.Clock + 1440) }

              let yesterday = [ saved 1 10 [] [ byTam ]; saved 2 (18 * 60) [] [] ]
              Expect.isEmpty (heals yesterday [] nextDay [ byTam ] |> snd) "a new day"

              let refused =
                  { saved 1 10 [] [ byTam ] with
                      Rejected = [ { Op = byTam; Errors = [ "no" ] } ] }

              Expect.isEmpty (heals [ refused ] [] hurtBram [ byTam ] |> snd) "care that was refused was not given"
              Expect.isEmpty (heals [ saved 1 10 [ medicine ] [ byTam ] ] [] hurtBram [ byTam ] |> snd) "a check was"
          }

          test "a won check comes before free care, and leaves the day's care" {
              let healed, rejected = heals [ saved 1 10 [] [ byTam ] ] [ medicine ] hurtBram [ byTam ]
              Expect.isEmpty rejected "accepted"
              Expect.equal healed [ bramId, 3 ] "by the check"
          }

          test "no care from a foe, in a fight, from a refuser, from one who is elsewhere or was just made" {
              let change edit =
                  { hurtBram with
                      Characters = hurtBram.Characters.Add(tamId, edit hurtBram.Characters[tamId]) }

              for before in
                  [ change (fun tam -> { tam with Attitude = Hostile })
                    change (fun tam ->
                        { tam with
                            Location = LocationId "ledge-cave" }) ] do
                  heals [] [] before [ byTam ] |> refusedFor "nothing on this page"

              let sources = Heals.ofPage hurtBram [] [] [] None
              let bram = hurtBram.Characters[bramId]
              let judge sources = Heals.behind sources hurtBram hurtBram bram "Old Tam binds the cut"
              Expect.isOk (judge sources) "he may"

              Expect.isError
                  (judge
                      { sources with
                          Unwilling = Set [ tamId ] })
                  "he said no"

              Expect.isError
                  (judge
                      { sources with
                          Known = sources.Known.Remove tamId })
                  "the answer made him"
          }

          test "beside paid care or what code healed, the Heal goes without a repair" {
              let tend = TendWound(HealerId "old-tam", bramId, miraId, 1)
              let kept, dropped = Rulings.dropApplied hurtBram [] [ tend; byTam ]
              Expect.equal kept [ tend ] "the paid care"
              Expect.equal (dropped |> List.map _.Op) [ byTam ] "not twice"

              let context =
                  { ctx [ 3 ] with
                      Healing =
                          Some(Heals.ofPage hurtBram [] [] [ Healed(bramId, 2, hurtBram.Characters[bramId].Hp) ] None) }

              let applied = Decide.applyInOrder context hurtBram [ Heal(bramId, "the night's rest", Full) ]
              Expect.isEmpty applied.Rejected "no repair"
              Expect.equal applied.Idle.Length 1 "dropped"
              Expect.isEmpty applied.Events "no more healing"
          }

          test "anyone outside the party heals as the story says, and so does everybody off a Resolver's page" {
              let heal = Heal(tamId, "he rests", Light)
              let healed, rejected = heals [] [] (hurt tamId world) [ heal ]
              Expect.isEmpty rejected "Tam"
              Expect.equal healed.Length 1 "healed"

              let _, _, rejected = Decide.applyOps (ctx [ 3 ]) hurtBram [ scratch ]
              Expect.isEmpty rejected "no page to ask"
          }

          test "who is still hurt after a refused Heal: not the healed, the whole, the dead or a page that refused none" {
              let refusal op =
                  { Op = op
                    Errors = [ "nothing on this page heals; leave the Heal out" ] }

              let names refused events world = Heals.stillHurt refused events world |> List.map _.Id
              let mira = Heal(miraId, "luck", Full)
              Expect.equal (names [ refusal scratch; refusal scratch ] [] hurtBram) [ bramId ] "once"

              Expect.equal
                  (names [ refusal mira; refusal scratch ] [] hurtBoth)
                  [ miraId; bramId ]
                  "both, in sheet order"

              Expect.isEmpty (names [ refusal mira ] [] hurtBram) "Mira is not hurt"
              Expect.isEmpty (names [] [] hurtBram) "nothing refused"

              Expect.isEmpty
                  (names
                      [ { Op = scratch
                          Errors = [ "Bram is not hurt" ] } ]
                      []
                      hurtBram)
                  "another reason"

              let healed amount = [ Healed(bramId, amount, hurtBram.Characters[bramId].Hp) ]
              Expect.isEmpty (names [ refusal scratch ] (healed 2) hurtBram) "a rest healed him"
              Expect.equal (names [ refusal scratch ] (healed 0) hurtBram) [ bramId ] "by nothing"

              let died = Evolve.fold hurtBram [ LifeChanged(bramId, Dead) ]
              Expect.isEmpty (names [ refusal scratch ] [] died) "dead"

              Expect.equal
                  (Heals.stillHurtLine [ hurtBoth.Characters[miraId]; hurtBoth.Characters[bramId] ])
                  "But none of this heals Mira and Bram: every wound is still there, and hurts as before."
                  "two"
          } ]
