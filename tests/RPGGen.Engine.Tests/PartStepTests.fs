/// The dead one's part goes to somebody else (#486, docs/design/lost-part.md): Core's list and checks, and the step.
module RPGGen.Engine.Tests.PartStepTests

open System.Collections.Concurrent
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests
open RPGGen.Engine.Tests.ArcStepTests

let private run (work: Task<'result>) = work.GetAwaiter().GetResult()

/// A story whose act 1 has lost an event at Far Tower that needed Netta: she died on page 1.
let private lossAt (life: Life) =
    let opening, _, far = placedPages ()
    let world = Evolve.ofPages [ opening ]
    let netta = world.Characters.Values |> Seq.find (fun who -> who.Name = "Netta Crane")

    let entry =
        { world.Arc.Value.Cast.Head with
            Key = CastKey "holder"
            Name = netta.Name
            Role = "the miller who hid the salt ledger under her own floor"
            Kind = CastPerson
            Bound = Some(Character netta.Id, 0) }

    let events =
        opening.Events
        |> List.map (fun event ->
            match event with
            | ActDetailed(act, beats, cast) ->
                let beats =
                    beats
                    |> List.map (fun beat ->
                        if beat.Key = far.Key then
                            { beat with
                                Needs = entry.Key :: beat.Needs }
                        else
                            beat)

                ActDetailed(act, beats, cast @ [ entry ])
            | other -> other)

    let lost = if life = Dead then [ BeatGone(far.Key, 1) ] else []

    [ { opening with Events = events }
      { blank 1 with
          Events = [ LifeChanged(netta.Id, life) ]
          Arced = Some lost } ],
    far

/// `pick` names the carrier with all the odds (None: NONE has them); the drafts come in turn, the last repeats.
let private fake (pick: string option) (drafts: LostPart.Draft list) =
    let asked = ConcurrentQueue<string>()
    let written = ConcurrentQueue<string>()

    asked,
    written,
    ({ Choose =
        fun question _ _ ->
            asked.Enqueue question

            let word =
                match pick with
                | None -> PartPrompts.none
                | Some name ->
                    question.Split '\n'
                    |> Array.find (fun line -> line.Contains $": {name}," || line.Contains $"there to see at {name},")
                    |> fun line -> line.Substring(0, line.IndexOf ':')

            Task.FromResult(Some(Map [ word, 1.0 ]))
       Write =
         fun prompt _ ->
             written.Enqueue prompt
             Task.FromResult(Ok drafts[min (written.Count - 1) (drafts.Length - 1)]) }
    : PartStep.Calls)

let private step calls pages = run (PartStep.step calls (fakeWriter [ spine ]).Writer pages CancellationToken.None)

let private marks: LostPart.Draft =
    { What = "Drag marks in the dust stop at a loose board."
      Lead = "Someone hid a thing at Far Tower." }

[<Tests>]
let tests =
    testList
        "a dead one's part (#486)"
        [ test "nothing is asked while they live" {
              let pages, _ = lossAt Alive
              let asked, _, calls = fake None [ marks ]
              Expect.equal (step calls pages) ([], None) "nothing"
              Expect.isEmpty asked "not asked"
          }

          test "the place alone shows it: a new event of the act that waits there, and asked once" {
              let pages, far = lossAt Dead
              let asked, _, calls = fake (Some "Far Tower") [ marks ]
              let events, problem = step calls pages
              Expect.isNone problem "whole"
              Expect.equal asked.Count 2 "both orders"

              match events with
              | [ PartMoved(lost, _, 1, Some beat, []) ] ->
                  Expect.equal lost far.Key "for the lost one"
                  Expect.equal (beat.What, beat.Needs, beat.Act) (marks.What, [ CastKey "far" ], far.Act) "at its place"
                  Expect.isFalse beat.Turn "the act has its turning point"

                  let last = List.last pages

                  let pages =
                      [ pages.Head
                        { last with
                            Arced = Some(last.Arced.Value @ events) } ]

                  let arc = (Evolve.ofPages pages).Arc.Value
                  Expect.isTrue (StoryArc.tryBeat beat.Key arc |> Option.exists StoryArc.waiting) "it waits"
                  Expect.isNone (LostPart.wanted (pages @ [ blank 2 ])) "once"
              | other -> failtest $"{other}"
          }

          test "NONE in either order: it stays lost, and is not asked about again" {
              let pages, _ = lossAt Dead
              let _, written, calls = fake None [ marks ]

              match step calls pages with
              | [ PartMoved(_, _, 1, None, []) ], None -> Expect.isEmpty written "nothing written"
              | other -> failtest $"{other}"
          }

          test "words that tell a secret are refused, once written again, and the writer never sees it" {
              let pages, _ = lossAt Dead

              let leak =
                  { marks with
                      What = "A note says the miller hid the salt ledger under her own floor." }

              let _, written, calls = fake (Some "Far Tower") [ leak; marks ]
              let events, problem = step calls pages
              Expect.isNone problem "the second is good"
              Expect.isTrue (events |> List.exists (fun event -> event.IsPartMoved)) "kept"
              Expect.equal written.Count 2 "twice"
              Expect.isFalse (written |> Seq.exists _.Contains("under her own floor")) "no secret in either request"

              let _, _, calls = fake (Some "Far Tower") [ leak ]

              match step calls pages with
              | [ PartMoved(_, _, _, None, _) ], Some _ -> ()
              | other -> failtest $"{other}"
          }

          test "the party, somebody alive at an empty place and the old words are refused; the dead may be named" {
              let pages, _ = lossAt Dead
              let world = Evolve.ofPages pages
              let beat, _, _ = (LostPart.wanted pages).Value

              let place = LostPart.carriers pages beat |> List.find (fun carrier -> carrier.Kind = CastPlace)

              let faults what = (LostPart.problems pages beat place { marks with What = what }).Length

              let hero = world.Characters[world.Party.Head].Name
              Expect.equal (faults marks.What) 0 "good"
              Expect.equal (faults "Netta Crane lies there beside a loose board.") 0 "the dead one's body"
              Expect.equal (faults $"{hero} lifts a loose board.") 1 "the party"
              Expect.equal (faults beat.What) 1 "the old event"
              Expect.equal (faults "") 1 "no words"
          }

          test
              "somebody met who is not in the plan gets a place in it, with no secret; the event is the turning point if none waits" {
              let pages, far = lossAt Dead
              let world = Evolve.ofPages pages
              let beat, _, _ = (LostPart.wanted pages).Value

              let bram: LostPart.Carrier =
                  { Name = "Bram Hollis"
                    Kind = CastPerson
                    Entity = Some(Character(CharacterId "bram-hollis"))
                    Entry = None
                    Known = ""
                    Look = "a carter"
                    Pronouns = None
                    Site = LostPart.Stands world.PartyLocation }

              let made, cast = (LostPart.made world 1 beat bram marks).Value

              Expect.equal
                  (cast |> List.map (fun entry -> entry.Name, entry.Role))
                  [ "Bram Hollis", LostPart.metRole ]
                  "Bram alone"

              Expect.equal made.Needs.Head cast.Head.Key "it needs Bram"
              let moved = PartMoved(beat.Key, Character(CharacterId "x"), 1, Some made, cast)
              let after = Evolve.fold world [ moved ]
              Expect.equal (StoryArc.placeOf after.Arc.Value made) (Some world.PartyLocation) "where Bram is"

              let turnless =
                  Evolve.fold
                      world
                      [ for other in StoryArc.beatsOf far.Act world.Arc.Value do
                            if other.Turn then
                                BeatGone(other.Key, 1) ]

              let turn, _ = (LostPart.made turnless 1 beat bram marks).Value
              Expect.isTrue turn.Turn "the act can end"
          }

          test "chosen: it must beat NONE in both orders, and a failed order chooses nobody" {
              let pages, _ = lossAt Dead
              let beat, _, _ = (LostPart.wanted pages).Value
              let one = LostPart.carriers pages beat |> List.head
              let two = { one with Name = "Somebody else" }
              let order first second none = Some([ one, first; two, second ], none)
              Expect.equal (LostPart.chosen [ order 0.6 0.3 0.1; order 0.5 0.4 0.1 ]) (Some one) "both"
              Expect.isNone (LostPart.chosen [ order 0.9 0.0 0.1; order 0.3 0.1 0.6 ]) "one order only"
              Expect.isNone (LostPart.chosen [ order 0.9 0.0 0.1; None ]) "a failed order"

              Expect.isNone
                  (LostPart.chosen [ order 0.9 0.0 0.1; order 0.2 0.1 0.0 ])
                  "an order that mostly said something else"

              Expect.equal (LostPart.chosen [ order 0.7 0.2 0.1; order 0.2 0.6 0.1 ]) (Some one) "the most over both"
              Expect.isNone (LostPart.chosen [ order 0.8 0.0 0.2; order 0.0 0.9 0.1 ]) "the most loses to NONE in one"
          }

          test "the event is stored and read back, made or not" {
              let pages, far = lossAt Dead
              let gone = Character(CharacterId "netta-crane")
              let cast = (Evolve.ofPages pages).Arc.Value.Cast |> List.truncate 1

              for event in [ PartMoved(far.Key, gone, 1, Some far, cast); PartMoved(far.Key, gone, 1, None, []) ] do
                  let text = System.Text.Json.JsonSerializer.Serialize<Event>(event, Json.options)
                  Expect.equal (System.Text.Json.JsonSerializer.Deserialize<Event>(text, Json.options)) event "the same"
          }

          test "nobody dead, hostile or of the party is on the list" {
              let pages, _ = lossAt Dead
              let world = Evolve.ofPages pages
              let beat, gone, _ = (LostPart.wanted pages).Value
              let list = LostPart.carriers pages beat
              Expect.isLessThanOrEqual list.Length LostPart.most "six at most"

              for carrier in list do
                  Expect.notEqual carrier.Entity (Some gone) "not the dead one"

                  match carrier.Entity with
                  | Some(Character id) -> Expect.isFalse (List.contains id world.Party) "not the party"
                  | _ -> ()
          } ]
