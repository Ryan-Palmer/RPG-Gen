/// Acts 2 and 3 of a story that began in a known land (#516, docs/design/known-lands.md section 3), with made-up lands.
module RPGGen.Engine.Tests.KnownActsTests

open System
open System.Collections.Concurrent
open System.IO
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private vale = File.ReadAllText(Path.Combine(RegionStoreTests.fixtures, "vale-of-tamsin.json"))

/// The same land under other names, in another year or world, with roads of so many days.
let private land (id: string) (name: string) (year: int) (world: string) (roads: (string * int) list) =
    let ways =
        roads
        |> List.map (fun (other, days) -> $"""{{ "Text": "a road", "To": "{other}", "Days": {days} }}""")
        |> String.concat ", "

    let own = name.Split(' ') |> Array.last

    $"{id}.json",
    vale
        .Replace("vale-of-tamsin", id)
        .Replace("The Vale of Tamsin", name)
        .Replace("Tamsin's world", world)
        .Replace("\"Year\": 100,", $"\"Year\": {year}, \"Ways\": [ {ways} ],")
        .Replace("Mill Green", $"{own} Green")
        .Replace("Weigh House", $"{own} House")
        .Replace("Drowned Wheel", $"{own} Wheel")
        .Replace("Flour Loft", $"{own} Loft")

let private read (files: (string * string) list) : StoryLand list =
    let folder = Path.Combine(Path.GetTempPath(), $"rpggen-acts-{Guid.NewGuid():N}")

    try
        Directory.CreateDirectory folder |> ignore

        for file, text in files do
            File.WriteAllText(Path.Combine(folder, file), text)

        let lands, unread = RegionStore.openings folder
        Expect.isEmpty unread "every file reads"
        lands |> List.map _.Land
    finally
        if Directory.Exists folder then
            Directory.Delete(folder, true)

let private world = "Tamsin's world"
let private first = "The Vale of Tamsin"
let private second = "The Hill of Osk"
let private third = "The Coast of Penny"

/// Three lands in a row. Only the middle one's file tells of the roads.
let private three =
    [ land "vale" first 100 world []
      land "hill" second 103 world [ "vale", 4; "coast", 6 ]
      land "coast" third 104 world [] ]

let private setup (lands: StoryLand list) =
    let home = lands |> List.find (fun land -> land.Name = first)

    Setup.opening home.Spec |> Result.defaultWith (fun errors -> failwith $"{errors}")

let private drawnIn (files: (string * string) list) =
    let lands = read files
    let world = Evolve.fold Evolve.empty (setup lands)
    NextLand.drawn lands world world.PartyLocation

/// A writer that knows these lands; the last event of an act tells of the next land as it was asked to.
let private writerWith (lands: StoryLand list) =
    let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]

    fake,
    { fake.Writer with
        KnownLands = lands
        Act =
            fun count places prompt ct ->
                task {
                    let! drafted = fake.Writer.Act count places prompt ct

                    return
                        drafted
                        |> Result.map (fun act ->
                            { act with
                                Beats =
                                    act.Beats
                                    |> List.mapi (fun index beat ->
                                        if index = act.Beats.Length - 1 then
                                            { beat with
                                                What = $"A rider at {beat.Place} cries that the Farland burns." }
                                        else
                                            beat) })
                } }

let private wait (work: Task<'result>) = work.GetAwaiter().GetResult()

let private opening (writer: ArcStep.ArcWriter) (lands: StoryLand list) =
    let events = setup lands
    let world = Evolve.fold Evolve.empty events

    let arc, problem =
        Expect.wantOk (wait (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None)) "planned"

    Expect.isNone problem "all of it"

    { NotebookPromptTests.blank 0 with
        Events = events @ arc }

let private actOf (world: World) number = world.Arc.Value.Acts |> List.find (fun act -> act.Number = number)

/// The story with the land of this act made.
let private into (lands: StoryLand list) (number: int) (page: Page) =
    let world = Evolve.ofPages [ page ]
    let events = NextLand.opened lands [ page ] world (actOf world number)

    { page with
        Arced = Some(Option.defaultValue [] page.Arced @ events) },
    events

[<Tests>]
let tests =
    testList
        "acts in known lands (#516)"
        [ test "the draw keeps to the world, the years and roads that are not long" {
              Expect.equal (drawnIn three) [ second; third ] "a road counts from either end"

              let other files = List.take 1 three @ files

              Expect.isEmpty (drawnIn (List.take 1 three)) "alone"

              Expect.isEmpty
                  (drawnIn (other [ land "hill" second 103 "Another world" [ "vale", 4; "coast", 6 ]; three[2] ]))
                  "another world"

              Expect.isEmpty
                  (drawnIn (other [ three[1]; land "coast" third 106 world [] ]))
                  "six years from the first land, though three from the second"

              let far =
                  [ land "moor" "The Moor of Quill" 100 world [ "vale", 25; "isle", 2 ]
                    land "isle" "The Isle of Fenn" 100 world [] ]

              for heroes in 1..6 do
                  let lands = read (three @ far)
                  let world = Evolve.fold Evolve.empty (setup lands)

                  let world =
                      { world with
                          Trouble = Some(String('x', heroes)) }

                  Expect.equal (NextLand.drawn lands world world.PartyLocation) [ second; third ] "never the long road"

              Expect.equal (drawnIn (other far)) [ "The Moor of Quill"; "The Isle of Fenn" ] "but where it has no other"
          }

          test "ours and the known never lead to each other" {
              let lands = read three
              let names = NextLand.ours |> List.map _.Name

              for land in NextLand.ours do
                  let spec = land.Spec
                  let events = Expect.wantOk (Setup.opening spec) "it opens"
                  let world = Evolve.fold Evolve.empty (events @ NextLand.first spec events)
                  let drawn = NextLand.drawn lands world world.PartyLocation
                  Expect.hasLength drawn 2 land.Name
                  Expect.equal drawn (NextLand.drawn [] world world.PartyLocation) "the same as without the files"
                  Expect.isTrue (drawn |> List.forall (fun name -> List.contains name names)) "ours"
          }

          test "the land of an act is made as its file has it, with its people of the first land's year" {
              let lands = read three
              let _, writer = writerWith lands
              let page, events = into lands 2 (opening writer lands)
              let after = Evolve.ofPages [ page ]
              let region = after.Regions |> List.last
              Expect.equal (region.Name, region.World) (second, Some world) "a map of that world"
              Expect.equal region.Places.Count 4 "with its places"

              let judged =
                  region.Places
                  |> Seq.choose (fun place ->
                      after.Judged.TryFind place |> Option.map (fun safe -> after.Locations[place].Name, safe))
                  |> Seq.sort
                  |> Seq.toList

              Expect.equal judged [ "The Osk Green", true; "The Osk House", true; "The Osk Wheel", false ] "safe or not"

              let people =
                  events
                  |> List.collect (function
                      | ResidentsKnown people -> people
                      | _ -> [])

              // Mabry is known in the year 100 only, and that land's file is of the year 103.
              Expect.equal (people |> List.map _.Name) [ "Rowan Pell"; "Mabry" ] "of the story's now"
              Expect.isTrue (people |> List.forall (fun who -> who.Land = second)) "of that land"

              let miles =
                  events
                  |> List.pick (function
                      | WayMeasured way -> Some way.Miles
                      | _ -> None)

              Expect.equal miles (4 * 24) "four days off"
          }

          test "the writer is told no known land's name, and the next one's is put into its answer" {
              let lands = read three
              let fake, writer = writerWith lands
              let page = opening writer lands
              let story, _ = into lands 2 page
              let world = Evolve.ofPages [ story ]

              let act =
                  match wait (ArcStep.detailAct writer world [ story ] 2 1 CancellationToken.None) with
                  | Ok(ActDetailed(_, beats, _), _) -> beats
                  | other -> failtestf "%A" other

              Expect.stringContains (List.last act).What $"cries that {third} burns" "by code"

              let asked =
                  fake.Asked
                  |> Seq.filter (fun (agent, _) -> List.contains agent [ "spine"; "detail"; "routes" ])
                  |> Seq.map snd
                  |> Seq.toList

              Expect.isGreaterThan asked.Length 4 "the plan and two acts"

              for name in [ first; second; third ] |> List.map StoryArc.bareName do
                  Expect.isFalse (asked |> List.exists _.Contains(name)) name

              Expect.isTrue (asked |> List.exists _.Contains("go on to Farland, a land 6 days on foot")) "how far"
          }

          test "a land whose file is gone leaves its act on the map of the act before" {
              let lands = read three
              let _, writer = writerWith lands
              let page = opening writer lands
              let without name = lands |> List.filter (fun land -> land.Name <> name)

              let landsOf (known: StoryLand list) (page: Page) =
                  let world = Evolve.ofPages [ page ]
                  (NextLand.settled known world world.Arc.Value).Acts |> List.map _.Land

              Expect.equal (landsOf lands page) [ None; Some second; Some third ] "all there"
              Expect.equal (landsOf (without second) page) [ None; None; None ] "no way to the third either"
              Expect.equal (landsOf (without third) page) [ None; Some second; Some second ] "stays on the second"
              Expect.equal (landsOf [] page) [ None; None; None ] "no files at all"

              let written (known: StoryLand list) (page: Page) number =
                  let world = Evolve.ofPages [ page ]

                  wait (
                      ArcStep.detailAct
                          { writer with KnownLands = known }
                          world
                          [ page ]
                          number
                          1
                          CancellationToken.None
                  )

              for known in [ without second; [] ] do
                  Expect.isEmpty (into known 2 page |> snd) "nothing is made"
                  Expect.isOk (written known page 2) "and the act is written"

              let there, _ = into lands 2 page
              Expect.isEmpty (into (without third) 3 there |> snd) "nothing is made for act 3"
              Expect.isOk (written (without third) there 3) "and the act is written"
              Expect.isOk (written [] there 2) "a land that is made needs no file"
          }

          test "an act with a person of a published story is written again, once; a resident is no fault" {
              let lands = read three
              let fake, writer = writerWith lands
              let story, _ = into lands 2 (opening writer lands)
              let world = Evolve.ofPages [ story ]
              Expect.isTrue (world.Residents |> List.exists (fun who -> who.Name = "Rowan Pell")) "who lives there"

              // How often the act is asked for, with this person in the answers.
              let asked (name: string) =
                  let acts () = fake.Asked |> Seq.filter (fst >> (=) "detail") |> Seq.length
                  let before = acts ()

                  let writer =
                      { writer with
                          Published = [ "Grith"; "Rowan Pell" ]
                          Act =
                              fun nodes places prompt ct ->
                                  task {
                                      let! drafted = writer.Act nodes places prompt ct

                                      return
                                          drafted
                                          |> Result.map (fun act ->
                                              { act with
                                                  Cast =
                                                      [ { ArcStepTests.spine.Cast.Head with
                                                            Name = name
                                                            Kind = ArcDraft.Kind.Person } ]
                                                  Beats =
                                                      act.Beats
                                                      |> List.map (fun beat -> { beat with Needs = [ name ] }) })
                                  } }

                  Expect.isOk (wait (ArcStep.detailAct writer world [ story ] 2 1 CancellationToken.None)) name
                  acts () - before

              let usual = asked "Tobin"
              Expect.isGreaterThan usual 0 "asked for"
              Expect.equal (asked "Grith") (usual + 1) "of a published story"
              Expect.equal (asked "Rowan Pell") usual "a resident"
          }

          test "the reviser and the nights are told no known land's name either" {
              let lands = read three
              let _, writer = writerWith lands
              let story, _ = into lands 2 (opening writer lands)
              let world = Evolve.ofPages [ story ]
              let prompts = ConcurrentQueue<string>()

              let writer =
                  { writer with
                      Revise =
                          fun _ prompt _ ->
                              prompts.Enqueue prompt
                              Task.FromResult(Error "no answer")
                      Nights =
                          fun _ _ prompt _ ->
                              prompts.Enqueue prompt
                              Task.FromResult(Error "no answer") }

              let hidden = ArcStep.unnamed writer world 2

              let reviseIds: Schema.ReviseIds =
                  { Beats = []
                    Open = []
                    Nodes = []
                    Cast = []
                    Unbound = []
                    World = []
                    Acts = []
                    ActBreak = false }

              let words = $"From {first} by {second} to {third}."
              wait (hidden.Revise reviseIds words CancellationToken.None) |> ignore
              wait (hidden.Nights [] [] words CancellationToken.None) |> ignore

              Expect.equal
                  (List.ofSeq prompts)
                  (List.replicate 2 "From a land behind them by this land to Farland.")
                  "each by where it is"
          } ]
