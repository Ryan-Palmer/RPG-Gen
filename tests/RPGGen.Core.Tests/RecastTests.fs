/// The people of a new plan, changed before it is stored (#323, docs/design/plan-people.md), on the fixture story (Mira and Bram
/// at Cliff Foot, Old Tam and a wolf with them).
module RPGGen.Core.Tests.RecastTests

open System.Text.RegularExpressions
open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private person key name pronouns role wants : CastEntry =
    { Key = CastKey key
      Kind = CastPerson
      Name = name
      Role = role
      Wants = Some wants
      Bound = None
      Safe = false
      Hub = None
      Pronouns = Some pronouns }

let private beat key what needs : Beat =
    { Key = BeatKey key
      Act = 1
      What = what
      Lead = "a smear of tar on the quay"
      Turn = true
      Needs = needs
      Routes =
        [ { Text = "Tar on a door leads up the hill."
            Via = None } ]
      Opened = None
      Pushed = None
      Reached = None
      Lost = None }

let private plan (cast: CastEntry list) (what: string) : Event list =
    [ ArcDrafted
          { Throughline = "The bell of Cliff Foot is sold."
            Ending = "Will the bell ring again?"
            Opening =
              { Place = CastKey "k1"
                Situation = "The shrine is empty at dawn."
                Present = [] }
            Acts =
              [ { Number = 1
                  Question = "Who took the bell?"
                  Front =
                    { Name = "The sale"
                      Owner = cast |> List.tryHead |> Option.map _.Key
                      Wants = "To be gone before the tide."
                      Steps = []
                      Pace = ClockPace.Steady
                      TimeBound = false }
                  Began = Some 0
                  Ended = None
                  Detailed = false } ]
            Beats = [ beat "a1" what (cast |> List.map _.Key) ]
            Cast = cast
            Closed = None } ]

let private arcOf (events: Event list) =
    events
    |> List.pick (function
        | ArcDrafted arc -> Some arc
        | _ -> None)

let private recast events = Recast.people world [] events |> arcOf

/// The same man in plans whose dice differ (the dice come from the plan's words), so each card is dealt to him in some.
let private dealt (make: int -> Event list) = [ for number in 1..60 -> make number |> recast ]

let private vane role wants = person "k2" "Captain Silas Vane" Pronouns.He role wants

let private stays name events = Expect.equal (Recast.people world [] events) events $"{name}: left as written"

[<Tests>]
let tests =
    testList
        "Recast (#323)"
        [ test "a man nobody has met gets another name and dealt pronouns, in every line that speaks of him" {
              let arcs =
                  dealt (fun number ->
                      plan
                          [ vane
                                "A scarred gondolier who hides his debts."
                                "To clear his debts and keep the boat for himself." ]
                          $"Vane drags crate {number} up the steps, and drops it on Silas Vane's own boat.")

              for arc in arcs do
                  let entry = arc.Cast.Head
                  let name = entry.Name.Replace("Captain ", "")
                  let text = $"{entry.Role} {entry.Wants.Value} {arc.Beats.Head.What}"
                  Expect.isTrue (entry.Name.StartsWith "Captain ") "the title stays"
                  Expect.isFalse (Regex.IsMatch(text + entry.Name, "Vane|Silas")) text
                  Expect.stringContains arc.Beats.Head.What $"on {name}'s own boat" "the whole name is one name"

                  let own =
                      match entry.Pronouns with
                      | Some Pronouns.She -> "her debts", "for herself"
                      | Some Pronouns.He -> "his debts", "for himself"
                      | _ -> "their debts", "for themselves"

                  Expect.stringContains entry.Role (fst own) text
                  Expect.stringContains entry.Wants.Value (fst own) text
                  Expect.stringContains entry.Wants.Value (snd own) text

              Expect.equal
                  (arcs |> List.map _.Cast.Head.Pronouns.Value |> List.distinct |> List.sort)
                  [ Pronouns.She; Pronouns.He; Pronouns.They ]
                  "all three are dealt"

              Expect.isGreaterThan (arcs |> List.map _.Cast.Head.Name |> List.distinct).Length 40 "names seldom repeat"
          }

          test "the same story gives the same people" {
              let events = plan [ vane "A gondolier." "To clear his debts." ] "Vane sinks the boat."
              Expect.equal (recast events) (recast events) "twice"
          }

          test "\"he\" would need another verb for they, so they is not dealt there" {
              let arcs =
                  dealt (fun number ->
                      plan [ vane "A gondolier who says he is broke." "To hide." ] $"Vane sinks boat {number}.")

              Expect.isFalse (arcs |> List.exists (fun arc -> arc.Cast.Head.Pronouns = Some Pronouns.They)) "no they"

              for arc in arcs do
                  if arc.Cast.Head.Pronouns = Some Pronouns.She then
                      Expect.stringContains arc.Cast.Head.Role "says she is broke" "she"
          }

          test "a \"his\" that may be another's: the person is left alone, name too" {
              // The one bad change of the 45 first read: the debts are Bram's, and Bram is a hero, not one of the cast.
              stays "a hero" (plan [ vane "A debt collector." "To squeeze Bram for his mounting debts." ] "Vane waits.")
              stays "somebody" (plan [ vane "A gondolier." "To find the buyer and take his purse." ] "Vane waits.")

              stays
                  "another of the cast"
                  (plan
                      [ vane "A gondolier." "To hide."
                        person "k3" "Orsolo" Pronouns.He "A miller and his daughter's keeper." "To be left alone." ]
                      "Vane meets Orsolo and takes his lamp.")

              stays "a line of nobody's" (plan [ vane "A gondolier." "To hide." ] "A man runs, clutching his side.")
          }

          test "a role or a title with a sex in it: left alone" {
              for role in [ "A widower."; "A weathered fisherman."; "The king of the canals."; "A man in debt." ] do
                  stays role (plan [ vane role "To hide." ] "Vane waits.")

              stays "title" (plan [ person "k2" "Father Kaelen" Pronouns.He "A priest." "To hide." ] "Kaelen waits.")
          }

          test "what is said of somebody else does not hold a man back" {
              for what in
                  [ "Vane flees from the Doge's law."
                    "Vane waits while a drunken sailor drops his cup."
                    "Vane's men wait." ] do
                  let events = plan [ vane "A gondolier." "To hide." ] what

                  if what.Contains "sailor" then
                      stays "a pronoun beside another" events
                  else
                      Expect.notEqual (recast events).Cast.Head.Name "Captain Silas Vane" what
          }

          test "people who are met, asked for or named before are left alone" {
              let vaneOf = vane "A gondolier." "To hide."
              let events = plan [ vaneOf ] "Vane waits."

              stays
                  "met"
                  (plan
                      [ { vaneOf with
                            Bound = Some(Character(CharacterId "old-tam"), 0) } ]
                      "Vane waits.")

              let asked: GivenPerson =
                  { Name = "Silas Vane"
                    Pronouns = Some Pronouns.He
                    Role = "a gondolier"
                    Look = None
                    Talk = None }

              for name, before in
                  [ "given", { world with Given = [ asked ] }
                    "kept from an earlier book", { world with KeptPeople = [ asked ] }
                    "in the lore",
                    { world with
                        Lore = [ "Vane once owned the quay." ] } ] do
                  Expect.equal (Recast.people before [] events) events name

              let page =
                  { ArcTests.blank with
                      Narration = "A gull cried over Vane's boat." }

              Expect.equal (Recast.people world [ page ] events) events "on a page"
          }

          test "a woman and one who is they get a new name only; a band and a by-name keep theirs" {
              let arc =
                  plan
                      [ person "k2" "Elowen" Pronouns.She "A courier with her satchel." "To keep her word."
                        person "k3" "Thistle" Pronouns.They "A splitter of slate." "To be believed."
                        person "k4" "The Grey Hand" Pronouns.They "A gang of smugglers." "To own the quay."
                        person "k5" "Silt-Eye" Pronouns.She "A scavenger." "To leave." ]
                      "Elowen runs."
                  |> recast

              let names = arc.Cast |> List.map _.Name
              Expect.isFalse (List.contains "Elowen" names || List.contains "Thistle" names) $"%A{names}"
              Expect.equal names[2..] [ "The Grey Hand"; "Silt-Eye" ] "as they were"

              Expect.equal
                  (arc.Cast |> List.map _.Pronouns.Value)
                  [ Pronouns.She; Pronouns.They; Pronouns.They; Pronouns.She ]
                  "pronouns as they were"

              Expect.equal arc.Cast.Head.Role "A courier with her satchel." "her words too"
              Expect.stringContains arc.Beats.Head.What names[0] "her new name"
          }

          test "a later act: only its new people, and nobody the arc has already" {
              let arc = plan [ vane "A gondolier." "To hide." ] "Vane waits." |> arcOf
              let world = Evolve.fold world [ ArcDrafted arc ]

              let detail =
                  ActDetailed(
                      2,
                      [ beat "b2" "Marlo rows past Vane's boat." [] ],
                      [ person "k9" "Marlo" Pronouns.She "A rower." "To win." ]
                  )

              match Recast.people world [] [ detail ] with
              | [ ActDetailed(2, [ told ], [ marlo ]) ] ->
                  Expect.notEqual marlo.Name "Marlo" "new"
                  Expect.equal told.What $"{marlo.Name} rows past Vane's boat." "Vane is stored already"
              | other -> failtest $"%A{other}"
          }

          test "no new name is like one that the story has" {
              let used = [ "mir"; "bra"; "old"; "tam" ]

              for arc in dealt (fun number -> plan [ vane "A gondolier." "To hide." ] $"Vane sinks boat {number}.") do
                  let name = arc.Cast.Head.Name.Replace("Captain ", "").ToLowerInvariant()
                  Expect.isFalse (List.contains name[..2] used) name
          } ]
