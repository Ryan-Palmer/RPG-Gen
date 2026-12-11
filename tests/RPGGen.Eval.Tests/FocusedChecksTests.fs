/// Spike #178's decision logic (docs/design/focused-checks.md): the roll rule, what each answer does to an action,
/// the stored-DC branch (no labelled fixture holds a DC, so only these tests cover it), the cost count and the record's
/// round trip.
module RPGGen.Eval.Tests.FocusedChecksTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Eval.FocusedChecks

let private mira = CharacterId "mira"
let private chest = ObstacleId "iron-chest"
let private beach () = Fixtures.world "compass-beach"

let private act kind =
    { Actor = mira
      Intent = "Mira forces the iron chest"
      Kind = kind }

let private sure = Some { Roll = 0.05; No = 0.95 }
let private doubtful = Some { Roll = 0.6; No = 0.4 }

let private asked =
    { notAsked with
        Open = true
        RollOdds = [ doubtful; doubtful ]
        Check = Some(AbilityCheck Strength)
        Against = Some chest
        TargetAsked = true
        AskedDc = Some Hard
        RollSeconds = 0.4
        SkillSeconds = 0.3
        TargetSeconds = 0.2
        DcSeconds = 0.25 }

[<Tests>]
let tests =
    testList
        "focused checks (#178)"
        [ testList
              "the roll rule"
              [ test "no roll only when every order is sure of NO" {
                    Expect.isFalse (rollsAt 0.7 [ sure; sure ]) "both orders sure"
                    Expect.isTrue (rollsAt 0.7 [ sure; doubtful ]) "one order in doubt"
                    Expect.isTrue (rollsAt 0.75 [ sure; Some { Roll = 0.28; No = 0.72 } ]) "0.72 is under 0.75"
                }
                test "missing odds, no odds or too little mass roll" {
                    Expect.isTrue (rollsAt 0.7 [ sure; None ]) "an order with no odds"
                    Expect.isTrue (rollsAt 0.7 []) "no orders"
                    Expect.isTrue (rollsAt 0.7 [ sure; Some { Roll = 0.01; No = 0.3 } ]) "under half the mass"
                }
                test "the threshold is play's" { Expect.equal threshold Mechanics.rollCheckThreshold "play's 0.7" } ]
          testList
              "decide"
              [ test "kinds the Interpreter keeps are never changed" {
                    let rolling =
                        { asked with
                            RollOdds = [ doubtful; doubtful ] }

                    for kind in
                        [ Impossible "nobody holds a potion"
                          Attack(CharacterId "wolf", None)
                          TakeRest LongRest
                          Check("dodge the rocks", SavingThrow Dexterity, Medium, Normal, None) ] do
                        let action = act kind
                        Expect.isFalse (isOpen (beach ()) action) $"{kind} is not open"
                        Expect.equal (decide 0.7 action { rolling with Open = false }) action $"{kind} kept"
                }
                test "checks and NoRoll are open" {
                    Expect.isTrue (isOpen (beach ()) (act (NoRoll "talking"))) "NoRoll"

                    Expect.isTrue
                        (isOpen (beach ()) (act (Check("force", AbilityCheck Strength, Easy, Normal, None))))
                        "a check"
                }
                test "NO turns a check into NoRoll and leaves a NoRoll as it was" {
                    let no = { asked with RollOdds = [ sure; sure ] }

                    match (decide 0.7 (act (Check("force", AbilityCheck Strength, Hard, Normal, None))) no).Kind with
                    | NoRoll _ -> ()
                    | other -> failtest $"expected NoRoll, got {other}"

                    let talk = act (NoRoll "talking")
                    Expect.equal (decide 0.7 talk no) talk "NoRoll kept"
                }
                test "ROLL on a NoRoll makes the focused check, Normal, with the intent as its reason" {
                    let decided = decide 0.7 (act (NoRoll "an easy lift")) asked

                    Expect.equal
                        decided.Kind
                        (Check("Mira forces the iron chest", AbilityCheck Strength, Hard, Normal, Some chest))
                        "the focused check"
                }
                test "ROLL on a check takes the asked skill and DC and keeps the Interpreter's reason and advantage" {
                    let decided =
                        decide
                            0.7
                            (act (Check("pry it open", SkillCheck Athletics, Easy, Advantage, None)))
                            { asked with
                                Check = Some(SkillCheck SleightOfHand)
                                AskedDc = Some Medium }

                    Expect.equal
                        decided.Kind
                        (Check("pry it open", SkillCheck SleightOfHand, Medium, Advantage, Some chest))
                        "asked skill and DC"
                }
                test "a failed skill or DC question falls back to the Interpreter's check" {
                    let decided =
                        decide
                            0.7
                            (act (Check("pry it open", SkillCheck Athletics, Easy, Normal, None)))
                            { asked with
                                Check = None
                                AskedDc = None }

                    Expect.equal
                        decided.Kind
                        (Check("pry it open", SkillCheck Athletics, Easy, Normal, Some chest))
                        "fallback"

                    let talk = act (NoRoll "talking")
                    Expect.equal (decide 0.7 talk { asked with AskedDc = None }) talk "nothing to fall back on"
                } ]
          testList
              "stored DCs (#135)"
              [ test "a DC that stands wins over the asked one, and the DC question is not counted" {
                    let world =
                        { beach () with
                            Dcs =
                                [ { Against = Thing(ItemId "iron-chest")
                                    Check = AbilityCheck Strength
                                    Difficulty = VeryHard } ] }

                    Expect.equal (heldDc world mira (AbilityCheck Strength) (Some chest)) (Some VeryHard) "held"
                    Expect.equal (heldDc world mira (SkillCheck Athletics) (Some chest)) None "another skill holds none"
                    Expect.equal (heldDc world mira (AbilityCheck Strength) None) None "no target, no DC"

                    let held =
                        { asked with
                            HeldDc = Some VeryHard
                            AskedDc = None }

                    let actions = focusedActions 0.7 world None [ act (NoRoll "an easy lift") ] [ held ]

                    match actions with
                    | [ { Kind = Check(_, AbilityCheck Strength, VeryHard, _, Some id) } ] when id = chest -> ()
                    | other -> failtest $"expected the held DC, got {other}"

                    Expect.equal (fst (flowCost 0.7 held)) 4 "two roll orders, skill, target; no DC question"
                }
                test "the page's settle keeps a stored DC even if an asked DC slipped through" {
                    let world =
                        { beach () with
                            Dcs =
                                [ { Against = Thing(ItemId "iron-chest")
                                    Check = AbilityCheck Strength
                                    Difficulty = VeryHard } ] }

                    match focusedActions 0.7 world None [ act (NoRoll "an easy lift") ] [ asked ] with
                    | [ { Kind = Check(_, _, VeryHard, _, _) } ] -> ()
                    | other -> failtest $"expected VeryHard, got {other}"
                }
                test "a very easy focused check needs no roll, as in play" {
                    let actions =
                        focusedActions
                            0.7
                            (beach ())
                            None
                            [ act (NoRoll "lift") ]
                            [ { asked with AskedDc = Some VeryEasy } ]

                    Expect.isTrue actions.Head.Kind.IsNoRoll "settleTrivial"
                } ]
          testList
              "cost and records"
              [ test "the flow's calls per action" {
                    Expect.equal (flowCost 0.7 notAsked) (0, 0.0) "not open"

                    Expect.equal
                        (fst (flowCost 0.7 { asked with RollOdds = [ sure; sure ] }))
                        2
                        "NO: the roll orders only"

                    Expect.equal (flowCost 0.7 asked) (5, 0.4 + 0.3 + 0.2 + 0.25) "ROLL: all five"
                    Expect.equal (fst (flowCost 0.7 { asked with TargetAsked = false })) 4 "nothing here to offer"
                }
                test "the reply schemas offer the 24 checks and the 6 rungs, no saving throw" {
                    let skill = Schema.forType<SkillReply> Schema.Ids.Empty
                    let dc = Schema.forType<DcReply> Schema.Ids.Empty

                    for name in [ "Athletics"; "SleightOfHand"; "AnimalHandling"; "Strength"; "Charisma" ] do
                        Expect.stringContains skill $"\"{name}\"" name

                    Expect.isFalse (skill.Contains "SavingThrow") "no save"

                    for name in [ "VeryEasy"; "Easy"; "Medium"; "Hard"; "VeryHard"; "NearlyImpossible" ] do
                        Expect.stringContains dc $"\"{name}\"" name
                }
                test "every choice maps to its check" {
                    Expect.equal (toCheck CheckChoice.SleightOfHand) (SkillCheck SleightOfHand) "a skill"
                    Expect.equal (toCheck CheckChoice.Strength) (AbilityCheck Strength) "an ability"
                }
                test "a record round-trips through focused.jsonl and scores the three arms" {
                    let item: Labelled.Item =
                        { Fixture = "compass-beach"
                          Input = "Bram puts his shoulder to the iron chest lid to wrench it open."
                          Label = "skill:Strength|Athletics" }

                    let check = act (Check("pry", AbilityCheck Strength, Easy, Normal, None))

                    let record =
                        { Item = item
                          Repeat = 1
                          Error = None
                          InterpreterSeconds = 1.0
                          Objected =
                            [ { check with
                                  Actor = CharacterId "bram" } ]
                          Rest = None
                          SharedSeconds = 0.0
                          // Play's Easy roll question said no roll.
                          Play =
                            [ { check with
                                  Actor = CharacterId "bram"
                                  Kind = NoRoll "ordinary" } ]
                          PlayCalls = 3
                          PlaySeconds = 0.6
                          Asked = [ asked ] }

                    let back =
                        match Json.deserialize<ItemRecord>(Json.serialize record) with
                        | Ok back -> back
                        | Error error -> failtest error

                    Expect.equal back record "round trip"
                    Expect.isTrue (outcome 0.7 Interp back).Correct "the Interpreter's Strength check"
                    Expect.isFalse (outcome 0.7 Play back).Correct "play dropped the roll"
                    Expect.isTrue (outcome 0.7 Focused back).Correct "focused rolled Strength"
                    Expect.equal (outcome 0.7 Focused back).Seconds (1.0 + 1.15) "the interpreter and the flow"

                    let report = agreement 0.7 [ back; { back with Repeat = 2 } ]
                    Expect.equal report.OpenActions 2 "one open action per repeat"
                    Expect.equal report.InterpreterRollsFocusedNot 0 "both roll"
                    Expect.equal report.DcMeanShift 2.0 "Easy to Hard is two rungs"
                    Expect.equal report.CallsPerOpenAction.Focused 5.0 "five calls each"
                    Expect.equal report.CallsPerOpenAction.Play 3.0 "the record's play calls"
                }
                test "the records a crash recovery meets round-trip too" {
                    let item: Labelled.Item =
                        { Fixture = "compass-beach"
                          Input = "We sleep on the beach."
                          Label = "rest:long" }

                    let records =
                        [ { Item = item
                            Repeat = 2
                            Error = Some "HTTP 500"
                            InterpreterSeconds = 0.5
                            Objected = []
                            Rest = None
                            SharedSeconds = 0.0
                            Play = []
                            PlayCalls = 0
                            PlaySeconds = 0.0
                            Asked = [] }
                          { Item = item
                            Repeat = 3
                            Error = None
                            InterpreterSeconds = 0.5
                            Objected = [ act (NoRoll "sleep"); act (Attack(CharacterId "wolf", None)) ]
                            Rest = Some LongRest
                            SharedSeconds = 0.3
                            Play = [ act (NoRoll "sleep"); act (Attack(CharacterId "wolf", None)) ]
                            PlayCalls = 0
                            PlaySeconds = 0.0
                            Asked =
                              [ { asked with
                                    RollOdds = [ None; sure ]
                                    HeldDc = Some VeryHard
                                    Errors = [ "roll: no odds" ] }
                                notAsked ] } ]

                    for record in records do
                        match Json.deserialize<ItemRecord>(Json.serialize record) with
                        | Ok back -> Expect.equal back record $"repeat {record.Repeat}"
                        | Error error -> failtest error

                    let path = System.IO.Path.GetTempFileName()

                    try
                        System.IO.File.WriteAllLines(path, records |> List.map Json.serialize)
                        Expect.equal (loadRecords path) records "loadRecords"
                    finally
                        System.IO.File.Delete path

                    Expect.isFalse (outcome 0.7 Focused records[0]).Correct "an error is wrong"
                    Expect.isSome (outcome 0.7 Focused records[0]).Error "and kept"
                    Expect.isTrue (outcome 0.7 Interp records[1]).Correct "the rest verdict adds the long rest"
                }
                test "an item is right in more than half its repeats" {
                    let item: Labelled.Item =
                        { Fixture = "compass-beach"
                          Input = "x"
                          Label = "no-roll" }

                    let one right : Labelled.Outcome =
                        { Item = item
                          Repeat = 1
                          Actions = []
                          Rolls = []
                          Correct = right
                          Seconds = 0.0
                          Error = None }

                    Expect.equal (classTally [ one true; one true; one false ]) [ "no-roll", 1, 1 ] "2 of 3"
                    Expect.equal (classTally [ one true; one false; one false ]) [ "no-roll", 0, 1 ] "1 of 3"
                } ] ]
