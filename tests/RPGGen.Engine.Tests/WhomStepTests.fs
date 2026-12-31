/// A blow that finds nobody in the log, at a monster that the page tells of (docs/design/real-monsters.md, section 6), through
/// a whole turn.
module RPGGen.Engine.Tests.WhomStepTests

open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private start = Evolve.fold Evolve.empty setup
let private miraId = CharacterId "mira"
let private guardId = CharacterId "skeleton-guard"

/// Answers the question "Whom is the blow at?" with the option that begins with these words, and no other question.
/// `absent`: the cast question too, before the new creature is there: the spell is for somebody who is not.
type private Whom(chosen: string, absent: bool) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            // The cast question, once it can offer the new creature.
            let isMade = body.Contains "rusty-heap-of-bones"

            if body.Contains "OnPeople" && (isMade || absent) then
                let answer =
                    if isMade then
                        """{"Answer":"OnPeople","People":["rusty-heap-of-bones"]}"""
                    else
                        """{"Answer":"OnAbsent","People":[]}"""

                let reply =
                    Json.serialize
                        {| id = "caster"
                           ``object`` = "chat.completion"
                           created = 0
                           model = Llm.defaults.Model
                           choices =
                            [ {| index = 0
                                 finish_reason = "stop"
                                 message =
                                  {| role = "assistant"
                                     content = answer |} |} ] |}

                return
                    new HttpResponseMessage(
                        Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                    )
            elif not (body.Contains "Whom is the blow at?") then
                return raise (HttpRequestException "no other question is answered")
            else
                asked.Enqueue body

                let letter =
                    body.Split "\\n"
                    |> Array.pick (fun line -> if line.Contains $": {chosen}" then Some(line.Substring(0, 1)) else None)

                let reply =
                    Json.serialize
                        {| id = "whom"
                           ``object`` = "chat.completion"
                           created = 0
                           model = Llm.defaults.Model
                           choices =
                            [ {| index = 0
                                 finish_reason = "stop"
                                 message =
                                  {| role = "assistant"
                                     content = letter |}
                                 logprobs =
                                  {| content =
                                      [ {| token = letter
                                           logprob = 0.0
                                           top_logprobs = [ {| token = letter; logprob = 0.0 |} ] |} ] |} |} ] |}

                return
                    new HttpResponseMessage(
                        Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                    )
        }

let private stair: Location =
    { start.Locations[start.PartyLocation] with
        Id = LocationId "stair-below"
        Name = "The Stair Below"
        Exits = [] }

let private guard =
    { start.Characters[miraId] with
        Id = guardId
        Name = "Skeleton Guard"
        Kind = NonPlayer
        Attitude = Hostile
        Concept = "a skeleton"
        Location = stair.Id }

let private tam =
    { guard with
        Id = CharacterId "old-tam"
        Name = "Old Tam"
        Attitude = Indifferent
        Concept = "a fisherman"
        Location = start.PartyLocation }

let private page number events narration =
    { NotebookPromptTests.blank number with
        Events = events
        Narration = narration }

let private pages =
    [ page
          0
          (setup
           @ [ LocationCreated stair
               ExitAdded(
                   start.PartyLocation,
                   { Label = "down the stair"
                     To = stair.Id
                     Tags = Set.empty }
               )
               CharacterCreated guard
               CharacterCreated tam ])
          "A heap of bones and rust stands up from the wet sand. The heap of bones comes at Mira with its jaw open." ]

/// Mira strikes at the only person whom the Interpreter could pick, who is no foe.
let private stab: PlannedAction =
    { Actor = miraId
      Intent = "Mira stabs the heap of bones"
      Kind = Attack(CharacterId "old-tam", None) }

let private turnOn (pages: Page list) (input: string) isRound (chosen: string) (actions: PlannedAction list) =

    task {
        let handler = new Whom(chosen, false)
        use http = new HttpClient(handler)

        let resolution: RoundResolution =
            { Turns = []
              Reply = None
              Ops = []
              Illustration = { Shot = "Mira strikes"; Mood = "grim" }
              Summary = "Mira struck." }

        // A page with no round is answered in another shape.
        let plain: Resolution =
            { Beat = "Mira strikes."
              Reply = None
              Time = Moments 6
              Ops = []
              Illustration = resolution.Illustration
              Summary = resolution.Summary }

        let resolved = if isRound then Json.serialize resolution else Json.serialize plain


        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = DrawnInTests.agent "interpreter" (Json.serialize { Actions = actions })
                WhomNamer = DrawnInTests.agent "whomnamer" """{"Name":"the heap of bones","Pronouns":"It"}"""
                Resolver = DrawnInTests.agent "resolver" resolved
                Narrator = DrawnInTests.agent "narrator" "Steel rings on bone." }

        let! page = Pipeline.turn engine PipelineTests.header pages input ignore CancellationToken.None

        return Expect.wantOk page "played", handler.Asked.Length
    }

let private turnOf input = turnOn pages input

let private turn isRound = turnOf "stab the heap of bones" isRound

let private struck (page: Page) =
    page.Rolls
    |> List.choose (function
        | Attacked(attacker, target, _, _, _, _, _, _) when attacker = miraId -> Some target
        | _ -> None)

[<Tests>]
let tests =
    testList
        "a blow at a monster that only the page has"
        [ testTask "a foe near by whom the answer names stays where they are" {
              let! (written: Page), asked = turn false "Skeleton Guard: the page" [ stab ]
              Expect.equal asked 2 "one question, in two orders"

              Expect.isFalse
                  (written.Events |> List.exists (fun event -> event.IsCharacterCreated || event.IsCharacterMoved))
                  "nobody comes"

              Expect.equal (written.Timings["whomasked"], written.Timings["whomnew"]) (1.0, 0.0) "counted"
          }

          testTask "one that nobody made is made, with the page's words, and is struck" {
              let! (written: Page), _ = turn true "a beast, a monster" [ stab ]

              match written.Events.Head with
              | CharacterCreated foe ->
                  Expect.equal (foe.Name, foe.Attitude) ("Heap of Bones", Hostile) "named from the page"
                  Expect.stringContains foe.Visual "stands up from the wet sand" "its look is the page's"
                  Expect.equal (struck written) [ foe.Id ] "the blow is rolled at it"
              | other -> failtestf "%A" other

              Expect.equal written.Timings["whomnew"] 1.0 "counted"
          }

          testTask "a prisoner struck in his bonds hides no monster, and takes no blow meant for one" {
              for attitude in [ Indifferent; Hostile ] do
                  let tied =
                      page
                          1
                          [ FoesPaid [ tam.Id ]
                            AttitudeChanged(tam.Id, attitude)
                            BoundSet(tam.Id, true)
                            ConditionAdded(tam.Id, Restrained, None) ]
                          "Old Tam lies tied. The heap of bones stands up from the wet sand and comes at Mira."

                  let! (written: Page), _ =
                      turnOn (pages @ [ tied ]) "stab the heap of bones" true "a beast, a monster" [ stab ]

                  Expect.isFalse (struck written |> List.contains tam.Id) $"{attitude}: not the prisoner"
                  Expect.equal written.Timings["whomnew"] 1.0 $"{attitude}: the monster is made"
                  Expect.isNonEmpty (struck written) $"{attitude}: and is struck"

                  let fight = Expect.wantSome (Evolve.ofPages (pages @ [ tied; written ])).Combat "a fight"

                  Expect.isFalse (fight.Order |> List.exists (fun one -> one.Id = tam.Id)) "he fights nobody"
          }

          testTask "another hero's check on the page where one is made is played" {
              let! (written: Page), _ =
                  turn
                      true
                      "a beast, a monster"
                      [ stab
                        { Actor = CharacterId "bram"
                          Intent = "Bram vaults over the crates"
                          Kind = Check("the crates", SkillCheck Acrobatics, Medium, Normal, None) } ]

              Expect.isTrue written.Events.Head.IsCharacterCreated "made"
          }

          testTask "a thing stays a thing: nobody comes" {
              let! (written: Page), asked = turn false "no enemy at all" [ stab ]
              Expect.equal asked 1 "the first order settles it"

              Expect.isFalse
                  (written.Events |> List.exists (fun event -> event.IsCharacterCreated || event.IsCharacterMoved))
                  "nobody"

              Expect.equal written.Timings["whomnew"] 0.0 "nothing"
          }

          testTask "a blow at somebody who is named is not asked about" {
              let! _, asked =
                  turnOf
                      "Mira stabs Old Tam"
                      true
                      "Skeleton Guard"
                      [ (let named = "Mira stabs Old Tam" in { stab with Intent = named }) ]

              Expect.equal asked 0 "not asked"
          }

          testTask
              "a spell that was read as a blow, or put on its own caster, is cast at the one who is made, whatever the words call them" {
              let spec =
                  { Samples.compass with
                      Party = [ Samples.drownedBell.Party[1]; Samples.compass.Party[1] ] }

              let setup = Setup.opening spec |> Result.defaultWith (failwithf "opening: %A")
              let fenn = CharacterId "fenn"

              let resolution: RoundResolution =
                  { Turns = []
                    Reply = None
                    Ops = []
                    Illustration =
                      { Shot = "Fenn burns it"
                        Mood = "grim" }
                    Summary = "Fenn burned it." }

              let burn: PlannedAction =
                  { Actor = fenn
                    Intent = "Fenn casts Burning Hands at the skeleton"
                    Kind = Attack(CharacterId "old-tam", None) }

              let engine acts absent =
                  { Shared.create (new HttpClient(new Whom("a beast, a monster", absent))) Llm.defaults with
                      Notebook = false
                      Interpreter = DrawnInTests.agent "interpreter" (Json.serialize { Actions = acts })
                      WhomNamer =
                          DrawnInTests.agent "whomnamer" """{"Name":"the rusty heap of bones","Pronouns":"It"}"""
                      Resolver = DrawnInTests.agent "resolver" (Json.serialize resolution)
                      Narrator = DrawnInTests.agent "narrator" "Fire runs over the bones." }

              let before =
                  page
                      0
                      (setup @ [ CharacterCreated tam ])
                      "A heap of bones and rust stands up from the wet sand. The heap of bones comes at Fenn."

              // `true`: the act was written as a roll, and the cast question finds nobody for the spell before the monster is there.
              // Another hero strikes first, and the spell that the model put on its own caster goes to the same foe.
              let bram = CharacterId "bram"

              let strike: PlannedAction =
                  { Actor = bram
                    Intent = "Bram strikes the heap of bones"
                    Kind = Attack(CharacterId "old-tam", None) }

              let onSelf =
                  { burn with
                      Intent = "Fenn burns the rusty heap of bones"
                      Kind = Cast(SpellId "burning-hands", [ fenn ]) }

              for acts, absent in
                  [ [ burn ], false
                    [ { burn with
                          Kind = Check("the fire", SkillCheck Arcana, Medium, Normal, None) } ],
                    true
                    [ { burn with Kind = onSelf.Kind } ], false
                    [ strike; onSelf ], false ] do
                  let! turned =
                      Pipeline.turn
                          (engine acts absent)
                          PipelineTests.header
                          [ before ]
                          (if List.contains strike acts then
                               "Bram strikes the heap of bones. Fenn casts Burning Hands at the skeleton."
                           else
                               "Fenn casts Burning Hands at the skeleton.")
                          ignore
                          CancellationToken.None

                  let written = Expect.wantOk turned "played"

                  Expect.isTrue
                      (written.Events
                       |> List.exists (function
                           | Damaged(who, _, Fire, _, _) -> who = CharacterId "rusty-heap-of-bones"
                           | _ -> false))
                      "it burns"

                  Expect.equal
                      (written.Actions
                       |> List.choose (fun act ->
                           match act.Kind with
                           | Attack(target, _) when act.Actor = bram -> Some target
                           | _ -> None))
                      (if List.contains strike acts then [ CharacterId "rusty-heap-of-bones" ] else [])
                      $"the other hero's blow is at it too: %A{written.Actions}"

                  Expect.isFalse
                      (written.Rolls
                       |> List.exists (function
                           | Attacked(who, _, _, _, _, _, _, _) -> who = fenn
                           | _ -> false))
                      "no fist"

                  let slots (world: World) =
                      world.Characters[fenn].Resources
                      |> Map.toList
                      |> List.filter (fst >> Spellcasting.isSlotPool)
                      |> List.sumBy (snd >> _.Current)

                  Expect.equal
                      (slots (Evolve.ofPages [ before ]) - slots (Evolve.ofPages [ before; written ]))
                      1
                      "one slot"
          }

          testTask "hiding won on the page before the fight counts in its first round, through a whole turn" {
              let hides won =
                  { NotebookPromptTests.blank 1 with
                      Narration = "Mira slips behind the net loft."
                      Rolls =
                          [ Checked(
                                miraId,
                                SkillCheck Stealth,
                                15,
                                { Faces = [ 12 ]
                                  Kept = 12
                                  Modifier = 5
                                  Total = 17
                                  Advantage = Normal },
                                won
                            ) ] }

              let near =
                  page
                      0
                      (setup
                       @ [ CharacterCreated
                               { guard with
                                   Location = start.PartyLocation } ])
                      "A skeleton guard stands at the loft."

              for won in [ true; false ] do
                  let! (written: Page), _ =
                      turnOn
                          [ near; hides won ]
                          "Mira stabs the Skeleton Guard"
                          true
                          "no enemy"
                          [ { Actor = miraId
                              Intent = "Mira stabs the Skeleton Guard"
                              Kind = Attack(guardId, None) } ]

                  Expect.isSome written.Round "a round"

                  Expect.equal
                      (written.Rolls
                       |> List.tryPick (function
                           | Attacked(who, _, _, roll, _, _, _, _) when who = miraId -> Some roll.Advantage
                           | _ -> None))
                      (Some(if won then Advantage else Normal))
                      $"won: {won}"

                  Expect.equal
                      (written.Events
                       |> List.exists (function
                           | TwoDice(who, _) -> who = miraId
                           | _ -> false))
                      won
                      "and why"
          } ]
