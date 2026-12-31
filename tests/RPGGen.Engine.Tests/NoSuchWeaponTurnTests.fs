/// A blow with a weapon that nobody here has, through whole turns (docs/design/no-such-weapon.md): alone it is answered and no
/// turn is spent; beside another hero's act only that act is played.
module RPGGen.Engine.Tests.NoSuchWeaponTurnTests

open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private start = Evolve.fold Evolve.empty setup

let private miraId, private bramId, private wolfId =
    CharacterId "mira", CharacterId "bram", CharacterId "beast"

let private beast =
    { start.Characters[miraId] with
        Id = wolfId
        Name = "Beast"
        Kind = NonPlayer
        Attitude = Hostile
        Concept = "a wolf"
        StatBlock = Some "wolf" }

let private one id side zone initiative =
    { Id = id
      Side = side
      Initiative = initiative
      Zone = zone }

let private quiet =
    [ { NotebookPromptTests.blank 0 with
          Events = setup @ [ CharacterCreated beast ]
          Narration = "The rain falls." } ]

let private fighting =
    quiet
    @ [ { NotebookPromptTests.blank 1 with
            Round = Some 1
            Events =
                [ FightBegan
                      { Round = 1
                        Order =
                          [ one miraId PartySide None 20
                            one bramId PartySide None 19
                            one wolfId FoeSide (Some Close) 5 ]
                        Timers = []
                        StartedOnPage = 1
                        Fled = None
                        Edges = None }
                  RoundBegan 2 ]
            Narration = "The beast circles." } ]

let private strikes who intent : PlannedAction =
    { Actor = who
      Intent = intent
      Kind = Attack(wolfId, None) }

let private sent pages input (acts: PlannedAction list) =
    task {
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))

        let resolution: RoundResolution =
            { Turns = []
              Reply = None
              Ops = []
              Illustration = { Shot = "the beast"; Mood = "grim" }
              Summary = "They fought." }

        let orders: Orders.RoundOrders =
            { Leave = None
              Orders =
                [ for act in acts ->
                      { Actor = MemberId(Id.character act.Actor)
                        Intent = act.Intent
                        Kind = Orders.OrderKind.Attack(TargetId "beast", None) } ] }

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = DrawnInTests.agent "interpreter" (Json.serialize { Actions = acts })
                Orders = DrawnInTests.agent "orders" (Json.serialize orders)
                Resolver = DrawnInTests.agent "resolver" (Json.serialize resolution)
                Narrator = DrawnInTests.agent "narrator" "Rain." }

        let turn = Shared.PlayerTurn.first input
        return! Pipeline.turnOrAsk engine PipelineTests.header pages turn ignore CancellationToken.None
    }

let private sling = strikes miraId "Mira aims her sling at the beast"

[<Tests>]
let tests =
    testList
        "a weapon that nobody here has, through a turn"
        [ for place, pages in [ "outside a fight", quiet; "in a fight", fighting ] do
              testTask $"{place} the player is told, and there is no page" {
                  let! (turned: Result<Shared.Turned, string>) =
                      sent pages "Mira shoots the beast with a sling." [ sling ]

                  match turned with
                  | Ok(Shared.DmAsks(reply, None)) ->
                      Expect.stringStarts reply "Mira has no sling, only " "what she has"
                      Expect.stringEnds reply "What does Mira do?" "asked"
                  | other -> failtest $"{other}"
              }

              testTask $"{place} Bram's blow is played, and Mira strikes nobody" {
                  let! (turned: Result<Shared.Turned, string>) =
                      sent
                          pages
                          "Bram strikes the beast and Mira shoots it with a sling."
                          [ strikes bramId "Bram strikes the beast"; sling ]

                  match turned with
                  | Ok(Shared.Written page) ->
                      let struck who =
                          page.Rolls
                          |> List.exists (function
                              | Attacked(attacker, _, _, _, _, _, _, _) -> attacker = who
                              | _ -> false)

                      Expect.equal (struck bramId, struck miraId) (true, false) "Bram alone"

                      Expect.exists
                          page.Rolls
                          (function
                          | Refused(who, why) -> who = miraId && why.StartsWith "Mira has no sling, only "
                          | _ -> false)
                          "the page says why"
                  | other -> failtest $"{other}"
              } ]
