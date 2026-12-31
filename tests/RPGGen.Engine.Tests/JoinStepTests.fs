/// Someone asked to join the party (#224), in a turn against a fake model: the command and typed words, what the person
/// is asked, what the Resolver is told, and that nobody joins by anything but the dice.
module RPGGen.Engine.Tests.JoinStepTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open Microsoft.Extensions.AI
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.AskPersonTests

let private tam = CharacterId "old-tam"

/// The words that tell the join questions apart.
let private invited = "to become one of the party"
let private willing = "The party asks you to join them"

/// The odds of a line that is probably no ask to join, as Bram's shout to a man in the surf was read (#559).
let private probablyNot = "PROBABLY NOT"

/// A model that answers each odds question by the first of `answers` whose words it holds, else NO. The questions are
/// kept.
type Answers(answers: (string * string) list) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            asked.Enqueue body

            let word =
                answers @ [ "calls for a dice roll", "ROLL"; "without magic", "YES"; "strike now?", "STRIKE" ]
                |> List.tryFind (fun (words, _) -> body.Contains words)
                |> Option.map snd
                |> Option.defaultValue "NO"

            let shares = if word = probablyNot then [ "NO", 0.65; "YES", 0.35 ] else [ word, 0.99 ]

            let tops =
                shares
                |> List.map (fun (word, share) -> $"""{{"token":"{word}","logprob":{log share}}}""")
                |> String.concat ","

            let reply =
                """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[TOPS]}]}}]}"""
                    .Replace("WORD", fst shares.Head)
                    .Replace("TOPS", tops)

            return
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(reply, Encoding.UTF8, "application/json")
                )
        }

type private Played =
    {
        Page: Page
        /// The world after the page.
        After: World
        Resolver: string list
        Asked: string list
        /// The question to the player, and what the model had been asked by then; None when there was none.
        Offered: (string * string list) option
    }

/// What the player answers when asked whether they mean to ask him to join.
type private Click =
    | Ask
    | CarryOn

/// `input` played as a turn after `story`. `kind`: the one action the Interpreter reads in typed words.
let private playAnswering
    (click: Click)
    (story: Page list)
    (input: string)
    (kind: ActionKind)
    (deed: Asked.Want)
    answers
    (ops: Op list)
    =
    task {
        let odds = new Answers(answers)
        let engine = Shared.create (new HttpClient(odds)) Llm.defaults
        let agent name (client: IChatClient) = Llm.agent client name "" 0.0f

        let resolver =
            new Scripted(
                [ for _ in 1..2 ->
                      fun () ->
                          Json.serialize
                              { ResolveTests.resolution with
                                  Ops = ops } ]
            )

        let act =
            { Actor = (Evolve.ofPages story).Party.Head
              Intent = "talk"
              Kind = kind }

        let reading: AskPerson.Reading =
            { Person = "old-tam"
              Way = Asked.Way.Asked
              Want = deed
              Thing = if deed = Asked.Want.Thing then Id.item knife.Id else AskedPrompts.noThing }

        // With an animal in the words, whom an unaimed check is for is left open (#319).
        let target = if input.Contains "wolf" then Obstacles.noTarget else "old-tam"

        let calling () = """{"Class":"Ranger"}"""

        let engine =
            { engine with
                Notebook = false
                Interpreter =
                    agent
                        "interpreter"
                        (new Scripted([ for _ in 1..2 -> fun () -> Json.serialize { Actions = [ act ] } ]))
                Targeter =
                    agent
                        "targets"
                        (new Scripted(
                            [ for _ in 1..2 ->
                                  fun () -> Json.serialize ({ Target = ObstacleId target }: Shared.TargetReply) ]
                        ))
                Asked = agent "asked" (new Scripted([ for _ in 1..2 -> fun () -> Json.serialize reading ]))
                Resolver =
                    agent
                        "resolver"
                        { new IChatClient with
                            member _.GetResponseAsync(messages, options, ct) =
                                // The class is asked of the Resolver's agent too.
                                if messages |> Seq.exists (fun message -> message.Text.Contains "Give the Class") then
                                    (new Scripted([ calling ]) :> IChatClient).GetResponseAsync(messages, options, ct)
                                elif
                                    messages |> Seq.exists (fun message -> message.Text.Contains "Give the Animal")
                                then
                                    (new Scripted([ fun () -> """{"Animal":"Goat"}""" ]) :> IChatClient)
                                        .GetResponseAsync(messages, options, ct)
                                else
                                    (resolver :> IChatClient).GetResponseAsync(messages, options, ct)

                            member _.GetStreamingResponseAsync(messages, options, ct) =
                                (resolver :> IChatClient).GetStreamingResponseAsync(messages, options, ct)

                            member _.GetService(_, _) = null
                            member _.Dispose() = () }
                Narrator = agent "narrator" (new NarrationTests.StubChat([ "The tide turns." ])) }

        let send sent = Pipeline.turnOrAsk engine PipelineTests.header story sent ignore CancellationToken.None

        let! first = send (Shared.PlayerTurn.first input)
        let asking = odds.Asked

        let! turned =
            match first with
            | Ok(Shared.DmAsks(_, who)) ->
                send
                    { Input = input
                      Answering = true
                      Invites = if click = Ask then who else None
                      Toward = None }
            | written -> Task.FromResult written

        let page =
            match turned with
            | Ok(Shared.Written page) -> page
            | other -> failtest $"no page: {other}"

        return
            { Page = page
              After = Evolve.ofPages (story @ [ page ])
              Resolver = resolver.Requests
              Offered =
                match first with
                | Ok(Shared.DmAsks(question, _)) -> Some(question, asking)
                | _ -> None
              Asked = odds.Asked }
    }

let private playAfter story input kind deed answers ops : Task<Played> =
    playAnswering Ask story input kind deed answers ops

let private play input kind deed answers ops : Task<Played> = playAfter pages input kind deed answers ops

let private talk = NoRoll "talk"

let private sway = Check("", SkillCheck Persuasion, Easy, Normal, Some(ObstacleId "old-tam"))

let private isIn (played: Played) = List.contains tam played.After.Party
let private count name (played: Played) = played.Page.Timings[name]

/// The page after `pages` (where Tam is a friend), with these events.
let private pagesWith events =
    pages
    @ [ { page0 with
            Number = pages.Length
            Events = events } ]

let private stranger = pagesWith [ AttitudeChanged(tam, Indifferent) ]

/// Old Tam as a stray that was made a commoner, and what tells it is one; food as offered.
let private isStray = "a person or an animal?"

let private offered = "something to eat or drink?"

/// A wolf made with its own block, wary of the party.
let private withWolf =
    pagesWith
        [ CharacterCreated
              { (Evolve.ofPages pages).Characters[tam] with
                  Id = CharacterId "grey-wolf"
                  Name = "Grey Wolf"
                  Class = None
                  StatBlock = Some "wolf"
                  Attacks = (Srd.tryStatBlock "wolf").Value.Attacks
                  Equipped = Set.empty
                  Attitude = Friendly } ]

let private eager = [ willing, "READY" ]
let private unwilling = [ willing, "BOUND" ]

[<Tests>]
let tests =
    testList
        "asked to join, in a turn (#224)"
        [ testTask "the command: an eager friend joins before the Resolver writes, which is told so" {
              let! (played: Played) = play "/recruit Old Tam" talk Asked.Want.Nothing eager []
              Expect.isTrue (isIn played) "one of them"
              Expect.equal played.After.Characters[tam].Class (Some "ranger") "the class picked"
              Expect.stringContains played.Resolver.Head "Old Tam agrees to join the party" "told"
              Expect.equal (count "joinyes" played) 1.0 "counted"
              Expect.isNone played.Offered "the command is not asked about"
              Expect.equal (count "companionasked" played) 0.0 "nobody asks whether he parts"
              Expect.equal (count "personasked" played) 0.0 "nor for a deed"
              Expect.isEmpty (Invariants.check (Evolve.ofPages pages) played.After) "invariants"
          }

          testTask "who is hired pays nobody for it" {
              let story = pagesWith [ GoldChanged(tam, 3) ]

              let! (played: Played) =
                  playAfter story "/recruit Old Tam" talk Asked.Want.Nothing eager [ ChangeGold(tam, -1) ]

              Expect.isTrue (isIn played) "one of them"
              Expect.isFalse (Evolve.pageEvents played.Page |> List.exists _.IsGoldChanged) "no coin moves"
          }

          testTask "a wait told on the page of joining holds, and an older one does not (#582)" {
              let foot = (Evolve.ofPages pages).PartyLocation
              let older = pagesWith [ WaitSet(tam, Some foot) ]

              let words = "Tam, will you be one of us? Tam, wait here until we are back."

              for input, deed, waits in [ "/recruit Old Tam", Asked.Want.Nothing, false; words, Asked.Want.Deed, true ] do
                  let! (played: Played) = playAfter older input talk deed ((invited, "YES") :: eager) []
                  Expect.isTrue (isIn played) input
                  Expect.equal (Escorted.isWaiting played.After played.After.Characters[tam]) waits input
          }

          testTask "one who joins goes with the party: the answer's own move of them is no refusal" {
              let cave: NewLocation =
                  { Name = "The Cave"
                    Description = "Dark."
                    Visual = "a cave"
                    ConnectTo = Some(Place "here")
                    WayThere = ""
                    WayBack = ""
                    PartyEntersNow = true }

              let! (played: Played) =
                  play
                      "/recruit Old Tam"
                      talk
                      Asked.Want.Nothing
                      eager
                      [ CreateLocation cave; MoveCharacter(tam, Place "the-cave") ]

              Expect.isTrue (isIn played) "one of them"
              Expect.equal played.After.Characters[tam].Location played.After.PartyLocation "with them"
              Expect.isEmpty played.Page.Rejected "nothing refused"
          }

          testTask "his willingness is asked from his own view, and never holds the player's words" {
              let! (played: Played) =
                  play "Come with us, Tam, you long to." talk Asked.Want.Deed ((invited, "YES") :: unwilling) []

              let questions = played.Asked |> List.filter (fun body -> body.Contains willing)

              Expect.equal questions.Length 2 "both orders"
              Expect.isFalse (questions |> List.exists _.Contains("you long to")) "not the player's words"

              match played.Page.Actions with
              | [ { Kind = Check(_, SkillCheck Persuasion, Hard, Disadvantage, Some _) } ] -> ()
              | actions -> failtestf "the hardest check in the place of the talk: %A" actions
          }

          testTask "a no is told, kept, and holds the page to it" {
              let warms = SetAttitude(tam, Friendly)

              // DC 20 with Disadvantage; the page's dice come from the story's seed, so this no is the same every time.
              let! (played: Played) = playAfter stranger "/recruit Old Tam" talk Asked.Want.Nothing unwilling [ warms ]

              Expect.isFalse (isIn played) "not one of them"
              Expect.stringContains played.Resolver.Head "was asked to join the party and refuses" "told"
              Expect.isTrue (played.After.Refusals.ContainsKey tam) "kept"
              Expect.isTrue (played.Page.Rejected |> List.exists (fun no -> no.Op = warms)) "he does not warm"
          }

          testTask "words that send a companion away part with him before the answer is written (#604)" {
              let withTam =
                  let world = Evolve.ofPages pages

                  pagesWith (
                      Expect.wantOk (Companions.join world "ranger" world.Characters[tam]) "joins"
                      @ [ GoldChanged(tam, 400) ]
                  )

              let sentAway = "Do these words part with"
              let words = "Mira thanks Old Tam and tells him that his road ends here; he should go home."
              let playTam answers = playAfter withTam words talk Asked.Want.Nothing answers []
              let! (played: Played) = playTam [ sentAway, "YES" ]
              Expect.isFalse (isIn played) "gone"
              Expect.equal played.After.Characters[tam].Attitude Friendly "a friend"
              Expect.stringContains played.Resolver.Head "THE PARTY PARTS WITH OLD TAM" "the answer is told"
              Expect.equal (count "sentaway" played) 1.0 "counted"
              Expect.equal (count "companionasked" played) 0.0 "and nobody asks again"
              Expect.isEmpty (Invariants.check (Evolve.ofPages withTam) played.After) "invariants"

              // "Give back the gold, then go": he is still one of them when the rest of the line is carried out.
              let hero = (Evolve.ofPages withTam).Party.Head

              let! (paid: Played) =
                  playAfter
                      withTam
                      "Mira asks Old Tam for the 300 gold that he carries for them, and sends him home."
                      talk
                      Asked.Want.Nothing
                      [ sentAway, "YES" ]
                      [ ChangeGold(tam, -300); ChangeGold(hero, 300) ]

              Expect.isEmpty paid.Page.Rejected "no gain from a stranger"

              Expect.equal
                  paid.After.Characters[hero].Purse
                  ((Evolve.ofPages withTam).Characters[hero].Purse + 300)
                  "the gold is back"

              Expect.isFalse (isIn paid) "and he is gone"

              // "We leave him here and walk on": he stays where the party stood, unless the answer says where he goes.
              let start = Evolve.ofPages withTam
              let onward = LocationId "mill"

              let toTheMill =
                  CreateLocation
                      { Name = "Mill"
                        Description = "A mill."
                        Visual = "a mill"
                        ConnectTo = Some(Place "here")
                        WayThere = "a path"
                        WayBack = "the path back"
                        PartyEntersNow = true }

              let! (left: Played) =
                  playAfter
                      withTam
                      "They leave Old Tam here for good and walk on."
                      talk
                      Asked.Want.Nothing
                      [ sentAway, "YES" ]
                      [ toTheMill ]

              Expect.equal left.After.PartyLocation onward "the party walks"
              Expect.isFalse (isIn left) "without him"
              Expect.equal left.After.Characters[tam].Location start.PartyLocation "he is where they left him"

              // Words that walk him there first part with him there (#574).
              let besideMill =
                  let way toward label : Exit =
                      { To = toward
                        Label = label
                        Tags = Set.empty }

                  let world = Evolve.ofPages pages

                  pagesWith (
                      Expect.wantOk (Companions.join world "ranger" world.Characters[tam]) "joins"
                      @ [ LocationCreated
                              { start.Locations[start.PartyLocation] with
                                  Id = onward
                                  Name = "Old Mill"
                                  Exits = [] }
                          ExitAdded(start.PartyLocation, way onward "a path")
                          ExitAdded(onward, way start.PartyLocation "the path back") ]
                  )

              let! (parted: Played) =
                  playAfter
                      besideMill
                      "They walk to the Old Mill, thank Old Tam and send him home."
                      talk
                      Asked.Want.Nothing
                      [ sentAway, "YES" ]
                      []

              Expect.equal parted.After.PartyLocation onward "they walked first"
              Expect.isFalse (isIn parted) "he is sent home"
              Expect.equal parted.After.Characters[tam].Location onward "and parts where they came to"

              // A farewell may be read as "he stays here" too (#582): he parts all the same, and waits for nobody.
              for story, words, ops in
                  [ withTam, "They leave Old Tam here for good and walk on.", [ toTheMill ]
                    besideMill, "They walk to the Old Mill and let Old Tam go home to his wife.", [] ] do
                  let answers = [ "What do these words say of", "STAY"; sentAway, "YES" ]
                  let! (gone: Played) = playAfter story words talk Asked.Want.Nothing answers ops
                  let tam' = gone.After.Characters[tam]
                  Expect.equal gone.After.PartyLocation onward "the party went"
                  Expect.isFalse (isIn gone || World.isAway gone.After tam') $"parted: {words}"
                  Expect.isFalse (Escorted.isWaiting gone.After tam') $"and waits for nobody: {words}"

              // He waits here already (evening 3): a goodbye parts with him all the same, and his wait is over.
              let waits = pagesWith []

              let waiting =
                  withTam
                  @ [ { waits[waits.Length - 1] with
                          Number = withTam.Length
                          Events = [ WaitSet(tam, Some start.PartyLocation) ] } ]

              let! (goodbye: Played) =
                  playAfter
                      waiting
                      "Mira tells Tam that their ways part here."
                      talk
                      Asked.Want.Nothing
                      [ "What do these words say of", "STAY"; sentAway, "YES" ]
                      []

              Expect.isFalse (isIn goodbye) "gone"
              Expect.equal (count "sentaway" goodbye) 1.0 "asked once"
              Expect.isFalse (Escorted.isWaiting goodbye.After goodbye.After.Characters[tam]) "and waits no longer"

              let! (joins: Played) = play "/recruit Old Tam" talk Asked.Want.Nothing ((sentAway, "YES") :: eager) []

              Expect.isTrue (isIn joins) "nobody who joins on the page is sent away by it"

              let! (stays: Played) = playTam []
              Expect.isTrue (isIn stays) "a NO leaves him where he is"
              Expect.equal (count "sendasked" stays) 1.0 "asked in one order"
          }

          testTask "a typed ask by a social check is the same ask, and that check is not rolled as well" {
              let! (played: Played) =
                  play "Mira urges Tam to come along for good." sway Asked.Want.Nothing ((invited, "YES") :: eager) []

              Expect.isTrue (isIn played) "one of them"
              Expect.equal (played.Offered |> Option.map fst) (Some "Ask Old Tam to join the party?") "asked first"
              Expect.isFalse (played.Page.Rolls |> List.exists _.IsChecked) "no roll for an eager friend"
          }

          testTask "words that say he has joined ask nobody, and the Resolver is told he has not" {
              for answer in [ "CLAIM"; "MAYBE" ] do
                  let! (played: Played) =
                      play "Tam joins us, as he promised." talk Asked.Want.Deed ((invited, answer) :: eager) []

                  Expect.isFalse (isIn played) $"{answer}: not one of them"
                  Expect.stringContains played.Resolver.Head "Old Tam has not joined the party" $"{answer}: told"
                  Expect.equal (count "joinoutside" played) 1.0 $"{answer}: counted"
                  Expect.equal (count "personasked" played) 0.0 $"{answer}: nor asked for the deed"
                  Expect.isFalse (played.After.Refusals.ContainsKey tam) $"{answer}: he said no to nobody"
          }

          testTask "a question about what is to be had here gets no card, whatever the odds say" {
              let line = "Tam, is there a bed here for two tired travellers tonight?"
              let! (played: Played) = play line talk Asked.Want.Deed ((invited, "YES") :: eager) []
              let! (plain: Played) = play line talk Asked.Want.Deed ((invited, "NO") :: eager) []
              Expect.isTrue played.Offered.IsNone "no card"
              Expect.equal (count "joinoutside" played) 0.0 "and no doubt"
              Expect.isFalse (played.Resolver.Head.Contains "has not joined the party") "nothing about joining"
              Expect.equal played.Asked plain.Asked "it plays as a line read as no ask"
          }

          testTask "words that are probably no ask play as any other line: every later question is asked (#559)" {
              for kind, want in [ talk, Asked.Want.Deed; sway, Asked.Want.Nothing ] do
                  let line = "Where can we get a boat, Tam? What are you not telling us?"
                  let read answer = play line kind want ((invited, answer) :: eager) []
                  let! (plain: Played) = read "NO"
                  let! (likely: Played) = read probablyNot
                  let! (doubted: Played) = read "MAYBE"

                  Expect.equal likely.Asked plain.Asked "the questions of a plain line"
                  Expect.isGreaterThan likely.Asked.Length doubted.Asked.Length "a line in doubt skips some"
                  Expect.isTrue likely.Offered.IsNone "no card"
                  Expect.equal (count "joinoutside" likely) 0.0 "not counted as doubt"
                  Expect.isFalse (likely.Resolver.Head.Contains "has not joined the party") "nothing about joining"
                  Expect.isFalse (isIn likely) "and nobody joins"
          }

          testTask
              "the player is asked before Tam is: carrying on asks him nothing, rolls nothing for it, and nobody joins" {
              for kind, want in [ talk, Asked.Want.Deed; sway, Asked.Want.Nothing ] do
                  let! (played: Played) =
                      playAnswering CarryOn pages "Come on, Tam, join us." kind want ((invited, "YES") :: eager) []

                  let asking = played.Offered |> Option.map snd |> Option.defaultValue []
                  Expect.isTrue played.Offered.IsSome "the player is asked"
                  Expect.isFalse (asking |> List.exists (fun (body: string) -> body.Contains willing)) "before he is"

                  Expect.isFalse
                      (played.Asked |> List.exists (fun (body: string) -> body.Contains willing))
                      "and he never is"

                  Expect.isFalse (isIn played) "nobody joins"
                  Expect.equal (played.Page.Actions |> List.map _.Kind) [ kind ] "the line as written"
                  Expect.isFalse (played.After.Refusals.ContainsKey tam) "no refusal is held"
                  Expect.stringContains played.Resolver.Head "not asking Old Tam to join the party" "told"
                  Expect.equal (count "joinaside" played) 1.0 "counted"
          }

          testTask
              "a call to give up read as an ask costs the player one click: carrying on keeps the check as written (#548)" {
              let foe = pagesWith [ AttitudeChanged(tam, Hostile) ]
              let line = "Tam, put the knife down and give up."
              let give = Check("", SkillCheck Persuasion, Medium, Normal, Some(ObstacleId "old-tam"))
              let answers = (invited, "YES") :: eager

              let! (carried: Played) = playAnswering CarryOn foe line give Asked.Want.Nothing answers []
              Expect.equal (carried.Offered |> Option.map fst) (Some "Ask Old Tam to join the party?") "asked first"
              Expect.equal (carried.Page.Actions |> List.map _.Kind) [ give ] "the check as written"
              Expect.isTrue (carried.Page.Rolls |> List.exists _.IsChecked) "and rolled"
              Expect.isFalse (carried.After.Refusals.ContainsKey tam) "no refusal is held"

              let! (asked: Played) = playAnswering Ask foe line give Asked.Want.Nothing answers []

              match asked.Page.Actions with
              | [ { Kind = Check(_, SkillCheck Persuasion, Hard, Disadvantage, Some _) } ] -> ()
              | actions -> failtestf "only Ask makes it an ask to join: %A" actions
          }

          testTask "a choice that cannot be asked is no way round the rules" {
              let refused = pagesWith [ JoinRefused(tam, { Attitude = Friendly; ActsEnded = 0 }) ]
              let engine = Shared.create (new HttpClient(new Answers([]))) Llm.defaults

              let sent: Shared.PlayerTurn =
                  { Input = "Come on, Tam, join us."
                    Answering = true
                    Invites = Some tam
                    Toward = None }

              let action =
                  { Actor = (Evolve.ofPages refused).Party.Head
                    Intent = "talk"
                    Kind = sway }

              let! (outcome: JoinStep.Outcome) =
                  JoinStep.ofWords engine (Evolve.ofPages refused) refused sent [ action ] CancellationToken.None

              Expect.isFalse outcome.Asking.IsAsks "his no still holds"
          }

          testTask "words that only ask a price: he is not asked, and a deal in the answer goes (#490)" {
              let price = "What do the heroes do in these words?"
              let mira = (Evolve.ofPages pages).Party.Head
              let sold = TransferItem(knife.Id, Destination(Id.character mira))
              let deal = [ sold; ChangeGold(mira, -2); ChangeGold(tam, 2) ]
              let paid = pagesWith [ PromiseKept(PromiseId "old-tam-1") ]

              for kind in [ talk; sway ] do
                  let! (asking: Played) =
                      playAfter paid "What does Tam want for the knife?" kind Asked.Want.Reward [ price, "NOT" ] deal

                  Expect.equal (count "priceonly" asking) 1.0 "only asking"
                  Expect.equal (count "personasked" asking) 0.0 "no wish of the party's to grant"
                  Expect.stringContains asking.Resolver.Head "THE PARTY ONLY ASKS ABOUT A PRICE" "the Resolver knows it"
                  Expect.equal (count "askingdropped" asking) 3.0 "the deal"
                  Expect.stringContains asking.Page.Beat "Nothing is bought yet" "the storyteller knows it"

                  Expect.equal
                      asking.After.Characters[mira].Purse
                      (Evolve.ofPages pages).Characters[mira].Purse
                      "no coin"

                  Expect.equal (World.itemsHeldBy tam asking.After |> List.map _.Id) [ knife.Id ] "still his"

              for word in [ "PAY"; "OTHER" ] do
                  let! (dealing: Played) =
                      playAfter paid "Two gold for the knife, Tam." talk Asked.Want.Thing [ price, word ] deal

                  Expect.equal (count "personasked" dealing) 1.0 word
                  Expect.isFalse (dealing.Resolver.Head.Contains "ONLY ASKS") "no note"
                  Expect.equal (count "askingdropped" dealing) 0.0 "nothing of ours goes"

              let! (plain: Played) = play "Mira watches the tide." talk Asked.Want.Nothing [] []
              Expect.equal (count "priceasked" plain) 0.0 "nobody wants anything"

              let! (owed: Played) = play "Would he go to thirty?" talk Asked.Want.Reward [ price, "NOT" ] []
              Expect.equal (count "priceasked" owed) 0.0 "he owes them a reward"
          }

          testTask "a place that the player names and nobody has told of: made, or said not to be there (#502)" {
              let line = "Mira and Bram walk to the airship dock."
              let ask word = play line talk Asked.Want.Nothing [ "airship dock", word ] []

              let! (near: Played) = ask "NEW"
              Expect.equal (count "placenew" near) 1.0 "it may well be near"
              Expect.stringContains near.Resolver.Head "the party sets out for" "the Resolver makes it"

              let! (nowhere: Played) = ask "NO"
              Expect.equal (count "placenowhere" nowhere) 1.0 "it cannot be here"
              Expect.stringContains nowhere.Resolver.Head "there is no such place here" "the Resolver says so"
              Expect.stringContains nowhere.Page.Narration "no such place as the airship dock here" "and the page"
              Expect.isFalse (near.Page.Narration.Contains "no such place") "not when it is made"

              let! (known: Played) = ask "SAME"
              Expect.equal (count "placeasked" known, count "placenew" known) (1.0, 0.0) "asked"
              Expect.isFalse (known.Resolver.Head.Contains "WHERE THEY GO") "and played as it was"

              let! (plain: Played) = play "Mira watches the tide." talk Asked.Want.Nothing [] []
              Expect.equal (count "placeasked" plain) 0.0 "nothing asked"
          }

          testTask "a known place in other words is walked to, unless nobody can say which it is (#589)" {
              let line = "Mira and Bram walk to the shack with the oars and shout for the owner."
              let here = (Evolve.ofPages pages).PartyLocation

              let hut =
                  { (Evolve.ofPages pages).Locations[here] with
                      Id = LocationId "ferry-hut"
                      Name = "Ferry Hut"
                      Description = "A low hut on the shingle."
                      Exits = [] }

              let way toward : Exit =
                  { To = toward
                    Label = "over the shingle"
                    Tags = Set.empty }

              let story = pagesWith [ LocationCreated hut; ExitAdded(here, way hut.Id); ExitAdded(hut.Id, way here) ]

              let start = Evolve.ofPages story
              let letter, place = (Sought.places start).Head

              let ask word = playAfter story line talk Asked.Want.Nothing [ "Which place is", word; "SAME", "SAME" ] []

              let! (known: Played) = ask letter
              Expect.equal (count "placeknown" known) 1.0 "it is that one"

              let goes = PartyMove.walkFor story start $"Mira and Bram walk to {place.Name} and shout for the owner."

              Expect.equal goes (Some place.Id) "the test's place is near"
              Expect.equal (count "walkedfirst" known, known.After.PartyLocation) (1.0, place.Id) "and they are there"

              let! (unsure: Played) = ask Sought.none
              Expect.equal (count "placeknown" unsure, count "walkedfirst" unsure) (0.0, 0.0) "nobody can say"
              Expect.equal unsure.After.PartyLocation start.PartyLocation "the page as before"
          }


          testTask "words that ask for something else play as before: he is asked for the deed" {
              let! (played: Played) = play "Tam, hold the lamp." talk Asked.Want.Deed [ invited, "NO" ] []
              Expect.equal (count "personasked" played) 1.0 "the deed"
              Expect.equal (count "joinasked" played) 0.0 "nobody asked to join"
              Expect.isNone played.Offered "nor the player"
              Expect.isFalse (played.Resolver.Head.Contains "JOINS THE PARTY") "no note"
          }

          testTask "while a no holds, typed words get no roll" {
              let refused = pagesWith [ JoinRefused(tam, { Attitude = Friendly; ActsEnded = 0 }) ]

              let! (played: Played) =
                  playAfter refused "Come on, Tam, join us." sway Asked.Want.Nothing ((invited, "YES") :: eager) []

              Expect.isFalse (isIn played) "still not"
              Expect.isFalse (played.Page.Rolls |> List.exists _.IsChecked) "no roll"
              Expect.stringContains played.Resolver.Head "Old Tam has not joined the party" "told"
          }

          testTask "a stray with food comes gladly, as the animal it is nearest to (#319)" {
              let! (played: Played) =
                  play "/recruit Old Tam with food" talk Asked.Want.Nothing [ isStray, "ANIMAL" ] []

              Expect.isTrue (isIn played) "one of them"
              let animal = played.After.Characters[tam]
              Expect.equal (animal.Class, animal.StatBlock) (None, Some "goat") "the block picked"
              Expect.isFalse (played.Asked |> List.exists _.Contains(willing)) "nobody asks how it stands"
              Expect.isFalse (played.Asked |> List.exists _.Contains(offered)) "the command says there is food"
              Expect.stringContains played.Resolver.Head "Old Tam is won over" "told"
              Expect.stringContains played.Resolver.Head "does not talk" "told that too"
              Expect.isEmpty (Invariants.check (Evolve.ofPages pages) played.After) "invariants"
          }

          testTask "a typed ask of an animal is read for food, and rolls Animal Handling without it (#319)" {
              for food in [ "YES"; "NO" ] do
                  let! (played: Played) =
                      play
                          "Come along with us for good, Tam."
                          talk
                          Asked.Want.Deed
                          [ invited, "YES"; isStray, "ANIMAL"; offered, food ]
                          []

                  match food, played.Page.Actions with
                  | "YES", [ { Kind = NoRoll _ } ] -> Expect.isTrue (isIn played) "a friend with food"
                  | "NO", [ { Kind = Check(_, SkillCheck AnimalHandling, Easy, Normal, Some _) } ] -> ()
                  | _, actions -> failtestf "%s: %A" food actions
          }

          testTask "an animal with a block of its own is known by it, also with no check to read it from (#319)" {
              let! (played: Played) =
                  playAfter
                      withWolf
                      "Mira throws the wolf some ham and calls it to come with them."
                      talk
                      Asked.Want.Nothing
                      [ invited, "YES"; offered, "YES" ]
                      []

              Expect.equal (played.Offered |> Option.map fst) (Some "Ask Grey Wolf to join the party?") "asked first"
              Expect.isTrue (List.contains (CharacterId "grey-wolf") played.After.Party) "one of them"
              Expect.isFalse (played.Asked |> List.exists _.Contains(isStray)) "its block says what it is"
          }

          testTask "words to a person that only mention an animal ask the person, and words to the animal ask it (#319)" {
              let vague = Check("", SkillCheck Persuasion, Easy, Normal, None)
              let asksTam, asksWolf = "ask Old Tam " + invited, "ask Grey Wolf " + invited

              for input, answers, asked in
                  [ "Mira begs the old fisherman to come with them, away from the wolf.", [ asksTam, "YES" ], "Old Tam"
                    "Come with us, wolf.", [ asksTam, "NO"; asksWolf, "YES" ], "Grey Wolf"
                    "Come with us, wolf.", [ asksTam, "MAYBE"; asksWolf, "YES" ], "Grey Wolf" ] do
                  let! (played: Played) =
                      playAnswering CarryOn withWolf input vague Asked.Want.Nothing (answers @ eager) []

                  Expect.equal (played.Offered |> Option.map fst) (Some $"Ask {asked} to join the party?") input

              // Doubt about one and a no for the other: the page is told about the one in doubt.
              let! (played: Played) =
                  playAfter withWolf "Tam and the wolf come along." vague Asked.Want.Nothing [ asksTam, "MAYBE" ] []

              Expect.stringContains played.Resolver.Head "Old Tam has not joined the party" "told"
          }

          testTask "an animal the party strikes at is not asked, and doubt about one keeps another's question (#319)" {
              let! (struck: Played) =
                  playAfter
                      withWolf
                      "Mira shoots the wolf."
                      (Attack(CharacterId "grey-wolf", None))
                      Asked.Want.Nothing
                      [ invited, "MAYBE" ]
                      []

              Expect.isFalse (struck.Asked |> List.exists _.Contains(invited)) "no question"

              // The reader finds a favour asked of Tam; the animal's question is in doubt.
              let! (doubted: Played) =
                  playAfter
                      withWolf
                      "Mira calls the wolf, and asks Tam for his knife."
                      talk
                      Asked.Want.Thing
                      [ invited, "MAYBE" ]
                      []

              Expect.stringContains doubted.Resolver.Head "Grey Wolf has not joined the party" "told"
              Expect.equal (count "personasked" doubted) 1.0 "Tam is still asked"
          }

          test "the page is told what a companion takes besides their own (#604)" {
              let thing name =
                  ItemCreated
                      { Id = ItemId(Slug.ofName name)
                        Name = name
                        Kind = Gear
                        Description = ""
                        Holder = HeldBy tam
                        Quantity = 1
                        Tags = Set.empty }

              let decided = Decide.unchecked (Rng.seeded 1UL)

              let joined =
                  Decide.applyInOrder
                      decided
                      (Evolve.fold (Evolve.ofPages pages) [ thing "Pole" ])
                      [ JoinParty(tam, "fighter") ]

              let told before =
                  let left = Decide.applyInOrder decided before [ LeaveParty(tam, Friendly) ]
                  Slice.facts before left.World left.Events |> List.filter _.Contains("parts from")

              let parts = "Old Tam parts from the party and no longer goes with them"
              Expect.equal (told joined.World) [ parts ] "only what is his"

              Expect.equal
                  (told (Evolve.fold joined.World [ thing "Silver Locket" ]))
                  [ $"{parts}, and takes away Silver Locket" ]
                  "and the locket"

              let used = [ thing "Silver Locket"; ItemDestroyed(ItemId "silver-locket", "broken") ]
              Expect.equal (told (Evolve.fold joined.World used)) [ parts ] "not what is no more"
          }

          testTask "any doubt whether someone is an animal is a person (#319)" {
              for answer in [ "PERSON"; "MAYBE" ] do
                  let! (played: Played) =
                      play "/recruit Old Tam" talk Asked.Want.Nothing ((isStray, answer) :: eager) []

                  Expect.equal played.After.Characters[tam].Class (Some "ranger") answer
          } ]
