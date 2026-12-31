/// Where an act's great moment (docs/design/deed-turns.md) and the plan's danger (docs/design/real-dangers.md) meet, played as whole
/// turns with the whole plot step after each: what the heroes do about the danger ends the act and pays once.
module RPGGen.Engine.Tests.ActsAndDangersTests

open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private blank = NotebookPromptTests.blank

/// The questions that the plot step has answered YES when a page shows the danger threatening the party.
let shown = [ "threatcheck"; "enemycheck" ]

/// The arc's writer, whose later acts have no part for Oriel: one who is needed again would wait.
let writer =
    let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]
    let without = List.filter ((<>) "Oriel Vane")

    { fake with
        Writer =
            { fake.Writer with
                Detail =
                    fun agent prompt ct ->
                        task {
                            let! drafted = fake.Writer.Detail agent prompt ct

                            return
                                drafted
                                |> Result.map (fun detail ->
                                    { detail with
                                        Beats =
                                            detail.Beats
                                            |> List.map (fun beat -> { beat with Needs = without beat.Needs }) })
                        }
                Act =
                    fun count places prompt ct ->
                        task {
                            let! drafted = fake.Writer.Act count places prompt ct

                            return
                                drafted
                                |> Result.map (fun detail ->
                                    { detail with
                                        Beats =
                                            detail.Beats
                                            |> List.map (fun beat -> { beat with Needs = without beat.Needs }) })
                        } } }

/// A page with what the plot step makes of it; these questions are answered YES.
let plotted (yes: string list) (pages: Page list) =
    task {
        let calls =
            { ArcStepTests.plotter (fun agent -> List.contains agent yes) writer with
                Menaces =
                    Some(fun _ ->
                        MenaceStepTests.answering [ "menacekind", "uses weapons"; "menaceaim", "attack them" ]) }

        let! step = PlotStep.plotStep calls pages CancellationToken.None
        let step: PlotStep.PlotStep = step
        let last = List.last pages

        return
            List.truncate (pages.Length - 1) pages
            @ [ { last with
                    Arced = Some step.Arc
                    Plotted = step.Notebook |> Option.orElse last.Plotted } ]
    }

let agent name client = Llm.agent client name "" 0.0f

/// The next page: the first hero does this, and the question whether it is a deed is answered so.
let private turnAskingBy
    (act: World -> PlannedAction)
    (isDeed: bool)
    (intent: string)
    (ops: Op list)
    (pages: Page list)
    =
    task {
        let words = if isDeed then [ "whether it is a deed" ] else []
        use http = new HttpClient(WayClueTests.saysYesTo words)

        let resolution: Resolution =
            { Beat = intent
              Time = Moments 6
              Ops = ops
              Reply = None
              Illustration = { Shot = "shot"; Mood = "mood" }
              Summary = "summary" }

        let action = act (Evolve.ofPages pages)

        let resolver = new AskPersonTests.Scripted([ fun () -> Json.serialize resolution ])

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = true
                Interpreter =
                    agent
                        "interpreter"
                        (new AskPersonTests.Scripted([ fun () -> Json.serialize { Actions = [ action ] } ]))
                Resolver = agent "resolver" resolver
                Narrator = agent "narrator" (new NarrationTests.StubChat([ "The tide turns." ])) }

        let! page = Pipeline.turn engine PipelineTests.header pages intent ignore CancellationToken.None
        return pages @ [ Expect.wantOk page "played" ], String.concat "\n" resolver.Requests
    }

let turnBy act isDeed intent ops pages : System.Threading.Tasks.Task<Page list> =
    task {
        let! pages, _ = turnAskingBy act isDeed intent ops pages
        return pages
    }

let private byFirst intent (world: World) =
    { Actor = world.Party.Head
      Intent = intent
      Kind = NoRoll "nothing to roll" }

let private turnAsking isDeed (intent: string) = turnAskingBy (byFirst intent) isDeed intent

let turn isDeed (intent: string) = turnBy (byFirst intent) isDeed intent

/// A turn that only looks, with a quiet plot step after it.
let look (pages: Page list) : System.Threading.Tasks.Task<Page list> =
    task {
        let! pages = turn false "looks about" [] pages
        return! plotted [] pages
    }

/// A story whose first act's danger is Oriel, who is with the party, and whose great moment is all that is left of the act (`isLeft`: its smaller events are left too). `isLast`: it
/// is the story's only act.
let openingWith (isLeft: bool) (isLast: bool) =
    let first = ArcStepTests.openingPage ()

    let events =
        first.Events
        |> List.map (function
            | ArcDrafted arc when isLast ->
                ArcDrafted
                    { arc with
                        Acts = [ arc.Acts.Head ]
                        Beats = arc.Beats |> List.filter (fun beat -> beat.Act = 1) }
            | event -> event)

    let world = Evolve.ofPages [ { first with Events = events } ]
    let arc = world.Arc.Value
    let owner = arc.Cast |> List.find (fun entry -> entry.Name = "Oriel Vane")
    let people = CastMade.made 3UL world [ owner ]
    let bound = StoryArc.bind (Evolve.fold world people) 0 people

    { first with
        Events =
            events
            @ people
            @ bound
            @ [ for beat in StoryArc.beatsOf 1 arc do
                    if not beat.Turn && not isLeft then
                        BeatReached(beat.Key, 0) ]
        Plotted = Some DangerStepTests.full }

let private opening = openingWith false

let orielIn (world: World) = world.Characters.Values |> Seq.find (fun person -> person.Name = "Oriel Vane")

/// The page that tells the moment, with the plot step after it.
let toldAs (yes: string list) isLast : System.Threading.Tasks.Task<Page list> =
    let first = opening isLast
    let arc = (Evolve.ofPages [ first ]).Arc.Value

    plotted
        yes
        [ first
          { blank 1 with
              Narration = "Oriel Vane bars the way."
              Events = [ BeatReached((StoryArc.turnOf 1 arc).Value.Key, 1) ] } ]

let told isLast = toldAs shown isLast

/// The danger warned of and not answered: the next page is the one on which it strikes.
let private striking isLast : System.Threading.Tasks.Task<Page list> =
    task {
        let! pages = told isLast
        let! pages = turn false "looks about" [] pages
        return! plotted [] pages
    }

/// The page on which it strikes.
let struck isLast : System.Threading.Tasks.Task<Page list> =
    task {
        let! pages = striking isLast
        let! pages = turn false "looks about" [] pages
        Expect.isTrue ((List.last pages).Events |> List.exists _.IsFightBegan) "it strikes"

        // It turned in the plot step, behind the page (`Bestiary.turnedWhenTold` reads it there).
        Expect.contains
            (pages[1].Arced |> Option.defaultValue [])
            (AttitudeChanged((orielIn (Evolve.ofPages pages)).Id, Hostile))
            "turned behind the page that told the moment"

        return pages
    }

/// The fight's last round: these events, its end, and the XP for it.
let round (how: FightEnd) (events: Event list) (pages: Page list) =
    let world = Evolve.fold (Evolve.ofPages pages) events
    let paid = world.Combat |> Option.map (Xp.endOfFight world) |> Option.defaultValue []

    pages
    @ [ { blank pages.Length with
            Round = Some 1
            Events = events @ paid @ Clock.endFight (Evolve.fold world paid) how } ]

let eventsOf (page: Page) = Evolve.pageEvents page

/// The awards of 100 XP or more: an act's or a job's.
let awards (page: Page) =
    eventsOf page
    |> List.choose (function
        | XpGained(who, amount) when amount >= 100 -> Some who
        | _ -> None)

let heroes (pages: Page list) = World.heroes (Evolve.ofPages pages) |> List.map _.Id

let faced (pages: Page list) = (Evolve.ofPages pages).Faced |> List.map (fun (act, _, how) -> act, how)

let ends (pages: Page list) = pages |> List.collect eventsOf |> List.filter _.IsActEnded |> List.length

let away = NotebookPromptTests.mill

let leaving (pages: Page list) = PartyMoved(away, (Evolve.ofPages pages).Party)

/// Eight pages that show her threatening them, each unanswered: longer than any danger rests. Does no fight begin?
let staysQuiet (pages: Page list) : System.Threading.Tasks.Task<bool> =
    let rec go count (pages: Page list) : System.Threading.Tasks.Task<bool> =
        task {
            if pages |> List.collect eventsOf |> List.exists _.IsFightBegan then
                return false
            elif count = 0 then
                return true
            else
                let! pages = plotted shown pages
                let! pages = turn false "looks about" [] pages
                return! go (count - 1) pages
        }

    go 8 pages

/// The moment told, and it is known what she is, but she could not turn yet, as beside other foes who would be too many with her.
let private notTurned () =
    task {
        let! (before: Page list) = told false
        let last = List.last before

        return
            List.truncate 1 before
            @ [ { last with
                    Arced =
                        last.Arced
                        |> Option.map (List.filter (fun event -> not (event.IsMenaceRisen || event.IsAttitudeChanged)))
                    Plotted = Some DangerStepTests.full } ]
    }

[<Tests>]
let tests =
    testList
        "an act's moment and its danger"
        [ testTask "beaten in the fight that it began: the act ends on the next page and pays once" {
              let! (pages: Page list) = struck false
              let oriel = orielIn (Evolve.ofPages pages)
              let pages = round FightEnd.Won [ LifeChanged(oriel.Id, Dead) ] pages
              Expect.equal (ends pages) 0 "not on a round"
              let! pages = turn false "looks about" [] pages
              Expect.equal (faced pages) [ 1, Faced.Fought(true, [ oriel.Id ]) ] "the fight is the deed"
              Expect.equal (awards (List.last pages)) (heroes pages) "each hero, once"
              let! pages = plotted [] pages
              let! pages = look pages
              Expect.equal (ends pages) 1 "ended once"
              Expect.equal (pages |> List.collect awards) (heroes pages) "and paid no more"
              Expect.equal (StoryArc.current (Evolve.ofPages pages).Arc.Value |> Option.map _.Number) (Some 2) "act 2"
          }

          testTask "spared by a deed: the act ends and pays, and nobody strikes after it" {
              let! (pages: Page list) = told false
              Expect.equal (orielIn (Evolve.ofPages pages)).Attitude Hostile "turned as the moment is told"
              let! pages = turn true "lets Oriel Vane go free with the ledger" [] pages
              let oriel = orielIn (Evolve.ofPages pages)

              Expect.isTrue
                  (faced pages
                   |> List.exists (function
                       | 1, Faced.Deed(_, _, Some owner, true) -> owner = oriel.Id
                       | _ -> false))
                  "done to her"

              Expect.equal (awards (List.last pages)) (heroes pages) "paid"
              let! quiet = staysQuiet pages
              Expect.isTrue quiet "the deed has settled it"
          }

          testTask "handed over on the page on which it would strike: that is the answer" {
              for isLast in [ false; true ] do
                  let! (pages: Page list) = striking isLast
                  let! (_: Page list), (asked: string) = turnAsking false "looks about" [] pages
                  Expect.stringContains asked "attacks as this page ends" "it was about to"

                  let! (pages: Page list), (asked: string) =
                      turnAsking true "hands Oriel Vane over to the reeve" [] pages

                  Expect.isFalse (asked.Contains "DANGER:") "its writer is told of the deed alone"
                  let last = List.last pages
                  Expect.isTrue (last.Events |> List.exists _.IsActEnded) "the act ends"
                  Expect.isFalse (last.Events |> List.exists _.IsFightBegan) "and no fight begins"
                  Expect.equal (orielIn (Evolve.ofPages pages)).Attitude Hostile "she is their enemy still"
                  Expect.equal (awards last) (heroes pages) "paid"
          }

          testTask "handed over before any page showed that she has turned: no page is told to show it" {
              let! (pages: Page list) = toldAs [] false
              let! (_: Page list), (asked: string) = turnAsking false "looks about" [] pages
              Expect.stringContains asked "has turned on the party" "it was to be shown"
              let! (_: Page list), (asked: string) = turnAsking true "hands Oriel Vane over to the reeve" [] pages
              Expect.isFalse (asked.Contains "DANGER:") "its writer is told of the deed alone"
          }

          testTask "a deed that failed settles nothing: the danger strikes on that page" {
              let! (pages: Page list) = striking false
              let world = Evolve.ofPages pages
              let oriel = orielIn world

              let strikesAfter cameOff =
                  let how = Faced.Deed(world.Party.Head, "talks her round", Some oriel.Id, cameOff)
                  let verdict: Deeds.Verdict = { Act = 1; Met = [ how ]; End = None }
                  Expect.equal (Deeds.settles oriel.Id verdict) cameOff "what the note goes by"
                  Dangers.attack world [ MomentFaced(1, pages.Length, how) ] |> List.isEmpty |> not

              Expect.isTrue (strikesAfter false) "failed"
              Expect.isFalse (strikesAfter true) "came off"
          }

          testTask "settled before it could turn: it does not turn on the page where the act ends, nor later" {
              let! (pages: Page list) = notTurned ()
              Expect.isFalse (Evolve.ofPages pages).Menaces.IsEmpty "she would attack"

              Expect.equal (orielIn (Evolve.ofPages pages)).Attitude Indifferent "not yet"
              let! pages = turn true "hands Oriel Vane over to the reeve" [] pages
              Expect.equal (ends pages) 1 "over"
              let! pages = plotted shown pages
              Expect.equal (orielIn (Evolve.ofPages pages)).Attitude Indifferent "dealt with"
              let! quiet = staysQuiet pages
              Expect.isTrue quiet "for good"
          }

          testTask
              "another deed ends the act and the danger turns on that page: beaten later, she pays as a foe and no more" {
              let! (pages: Page list) = notTurned ()
              let! pages = turn true "puts out the fire in the mill" [] pages
              let! (pages: Page list) = plotted shown pages
              let oriel = orielIn (Evolve.ofPages pages)
              Expect.equal (ends pages, oriel.Attitude) (1, Hostile) "over, and she turns"
              let! pages = turn false "looks about" [] pages
              let! pages = plotted [] pages
              let! (pages: Page list) = turn false "looks about" [] pages
              Expect.isTrue ((List.last pages).Events |> List.exists _.IsFightBegan) "she strikes after a warning"
              let! (pages: Page list) = look (round FightEnd.Won [ LifeChanged(oriel.Id, Dead) ] pages)
              Expect.equal (ends pages) 1 "no act ends by it"
              Expect.equal (faced pages).Length 1 "the fire was the deed"
              let paid = pages |> List.filter (fun page -> not (awards page).IsEmpty)
              Expect.isTrue (paid |> List.head |> _.Round |> Option.isNone) "the act"
              Expect.isTrue (paid |> List.tail |> List.forall _.Round.IsSome) "and after it only the fight"
          }

          testTask
              "attacked on the way to the next act: the act is left, the fight is no deed, and nobody is paid for the act" {
              let! (pages: Page list) = told false
              let tam = NotebookPromptTests.tam
              let world = Evolve.ofPages pages
              let going = [ leaving pages; CharacterMoved(tam, away); AttitudeChanged(tam, Hostile) ]

              let began, _ =
                  Combat.ambushWith
                      None
                      1UL
                      pages.Length
                      (Evolve.fold world going)
                      [ StartFight([ tam ], false, "a robber on the road") ]

              let! pages =
                  plotted
                      []
                      (pages
                       @ [ { blank pages.Length with
                               Events = going @ began } ])

              let! (pages: Page list) = look (round FightEnd.Won [ LifeChanged(tam, Dead) ] pages)
              Expect.equal (faced pages) [ 1, Faced.Left ] "left"
              Expect.equal (ends pages) 1 "over"
              Expect.isEmpty (pages |> List.collect awards) "unpaid"
              Expect.equal (orielIn (Evolve.ofPages pages)).Location world.PartyLocation "she stays where she was"
          }

          testTask "fled from: an earlier act is left and pays nothing" {
              let! (pages: Page list) = struck false
              let oriel = orielIn (Evolve.ofPages pages)
              let pages = round FightEnd.Fled [ leaving pages ] pages
              let! pages = look pages
              Expect.equal (faced pages) [ 1, Faced.Fought(false, [ oriel.Id ]); 1, Faced.Left ] "a try, and left"
              Expect.equal (ends pages) 1 "over"
              Expect.isEmpty (pages |> List.collect awards) "nobody is paid"
          }

          testTask "a third failed try pays as a won one does" {
              let! (pages: Page list) = struck false
              let oriel = orielIn (Evolve.ofPages pages)

              let tried =
                  { blank pages.Length with
                      Round = Some 1
                      Events = [ for page in [ 1; 2 ] -> MomentFaced(1, page, Faced.Fought(false, [ oriel.Id ])) ] }

              let pages = round FightEnd.Surrendered [] (pages @ [ tried ])
              let! pages = look pages
              Expect.equal (ends pages) 1 "at a price"
              Expect.equal (pages |> List.collect awards) (heroes pages) "paid"
          }

          testTask
              "the last act's danger: it warns and strikes, waits for those who flee, and beaten it closes the book" {
              let! (pages: Page list) = struck true
              let start = (Evolve.ofPages pages).PartyLocation
              let oriel = orielIn (Evolve.ofPages pages)
              let fled = round FightEnd.Fled [ leaving pages ] pages
              let! fled = look fled
              Expect.equal (ends fled) 0 "it waits"
              Expect.isSome (Evolve.ofPages fled).Moment "open"
              Expect.isEmpty (fled |> List.collect awards) "nobody is paid yet"
              let back = PartyMoved(start, (Evolve.ofPages fled).Party)
              Expect.isSome (Deeds.facing (Evolve.fold (Evolve.ofPages fled) [ back ])) "there on their return"

              let pages = round FightEnd.Won [ LifeChanged(oriel.Id, Dead) ] pages
              let! pages = look pages
              Expect.equal (pages |> List.collect awards) (heroes pages) "paid once"
              let! pages = look pages
              Expect.isTrue (StoryArc.closed (Evolve.ofPages pages)) "the book closes"
              Expect.equal (pages |> List.collect awards) (heroes pages) "and pays no more"
          }

          testTask "the next book: whom the heroes beat stays behind, and who got away is carried over as a foe" {
              let! (pages: Page list) = struck true
              let oriel = orielIn (Evolve.ofPages pages)

              let next (pages: Page list) =
                  task {
                      let! pages = look pages
                      let! pages = look pages
                      return Expect.wantOk (Sequel.ofBook "one" pages) "another book"
                  }

              let! (beaten: Sequel.Sequel) = next (round FightEnd.Won [ AttitudeChanged(oriel.Id, Indifferent) ] pages)
              Expect.isFalse (beaten.World.Characters.ContainsKey oriel.Id) "she stays in the tale"

              let tried =
                  { blank pages.Length with
                      Round = Some 1
                      Events = [ for page in [ 1; 2 ] -> MomentFaced(1, page, Faced.Fought(false, [ oriel.Id ])) ] }

              let! (lost: Sequel.Sequel) = next (round FightEnd.Surrendered [] (pages @ [ tried ]))
              let she: Character = Expect.wantSome (lost.World.Characters.TryFind oriel.Id) "she is still about"
              Expect.equal (she.Attitude, she.StatBlock) (Hostile, Some "tough") "a foe, as she was"
              Expect.isTrue lost.World.Menaces.IsEmpty "of no plan"
              let story = Evolve.ofPages pages
              // The sample's Old Tam has a fault of his own.
              Expect.equal (Invariants.check lost.World lost.World) (Invariants.check story story) "no new fault"
          }

          testTask "beaten after its act was left: as much dealt with as at the moment" {
              let! (pages: Page list) = struck false
              let oriel = orielIn (Evolve.ofPages pages)
              let! (pages: Page list) = look (round FightEnd.Fled [ leaving pages ] pages)
              let there = Evolve.fold (Evolve.ofPages pages) [ CharacterMoved(oriel.Id, away) ]

              let began, _ =
                  Combat.ambushWith
                      None
                      1UL
                      pages.Length
                      there
                      [ StartFight([ oriel.Id ], false, "she has followed them") ]

              let! pages =
                  pages
                  @ [ { blank pages.Length with
                          Events = CharacterMoved(oriel.Id, away) :: began } ]
                  |> round FightEnd.Won [ AttitudeChanged(oriel.Id, Indifferent) ]
                  |> look

              Expect.isEmpty (pages |> List.collect awards) "the act pays nothing"
              Expect.contains (Deeds.beaten (Evolve.ofPages pages)) oriel.Id "but they have beaten her"
          }

          testTask "a torn-out page: the act's end comes again, once" {
              let! (pages: Page list) = struck false
              let oriel = orielIn (Evolve.ofPages pages)
              let fought = round FightEnd.Won [ LifeChanged(oriel.Id, Dead) ] pages
              let! (once: Page list) = look fought
              let! again = look (List.truncate (once.Length - 1) once)
              Expect.equal (faced again) (faced once) "the same"
              Expect.equal (again |> List.collect awards) (heroes again) "paid once"

              // The page after which she turned, torn out and played again.
              let! (retold: Page list) =
                  plotted
                      shown
                      (List.truncate 1 once
                       @ [ { once[1] with
                               Arced = None
                               Plotted = None } ])

              let risings = retold |> List.collect eventsOf |> List.filter _.IsMenaceRisen
              Expect.equal risings.Length 1 "she turns again, once"
              Expect.equal (orielIn (Evolve.ofPages retold)).Attitude Hostile "a foe"
          } ]
