// #670: does the line that tells what a spell looks like change the page and the painter's brief? Ten turns with invented
// heroes, each with one cast, played as whole turns: the Interpreter and the Resolver are written here, the Narrator and
// the scene brief are the model's, each with the line and without it. Build first, then:
//   dotnet fsi spikes/spell-looks-670/trial.fsx --check                  (no model: prints the prompts with the line)
//   dotnet fsi spikes/spell-looks-670/trial.fsx <LM Studio address> [N]  (N times each, default 3)
// The model's words go to .run/spell-looks-670/ of this checkout: `read.md` with the two arms side by side in a random
// order, `key.txt` to open after the read.
#load "../refs.fsx"

open System
open System.IO
open System.Net
open System.Net.Http
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Core.Creation
open RPGGen.Engine

let check = fsi.CommandLineArgs |> Array.contains "--check"

let address, times =
    match List.ofArray fsi.CommandLineArgs |> List.tail with
    | [ "--check" ] -> None, 1
    | [ address ] -> Some address, 3
    | [ address; times ] -> Some address, int times
    | _ -> failwith "--check, or <LM Studio address> [N]"

let sefa = CharacterId "sefa"
let oddo = CharacterId "oddo"
let brute = CharacterId "marsh-brute"

type Turn =
    { Name: string
      Place: string
      Seen: string
      Input: string
      Actor: CharacterId
      Spell: string
      Targets: CharacterId list
      Foe: bool
      Beat: string
      Shot: string }

/// `beat`: what the Resolver would write, plainly, with no word of how the spell looks: the Narrator without the line has
/// only the spell's name and the player's words to go by.
let turn name place seen input beat actor spell =
    { Name = name
      Place = place
      Seen = seen
      Input = input
      Actor = actor
      Spell = spell
      Targets = []
      Foe = false
      Beat = beat
      Shot = seen }

let turns =
    [ turn
          "mage hand fetches"
          "The Ledger Room"
          "a narrow room of tall shelves, a brass key on a high hook, a lamp on the desk"
          "Sefa casts mage hand to fetch the brass key from the high hook."
          "Sefa gets the brass key down."
          sefa
          "mage-hand"
      turn
          "mage hand at a latch"
          "The Orchard Wall"
          "a high brick wall with a barred wooden door, the latch on the far side, dusk"
          "Sefa uses mage hand to lift the latch on the other side of the door."
          "Sefa lifts the latch and the door opens."
          sefa
          "mage-hand"
      turn
          "light on a staff"
          "The Salt Cellar"
          "a low cellar of white casks and dripping brick, pitch dark beyond the stair"
          "Sefa casts light on her staff and holds it up."
          "Sefa can see the cellar."
          sefa
          "light"
      turn
          "minor illusion"
          "The Toll Bridge"
          "a timber bridge with a toll hut, one sleepy keeper, mist on the river"
          "Sefa makes a minor illusion of a fat purse lying on the planks, away from her."
          "The keeper notices a purse on the planks."
          sefa
          "minor-illusion"
      turn
          "unseen servant"
          "The Dusty Kitchen"
          "a long kitchen with a cold hearth, stacked pots, a broom against the table"
          "Sefa calls an unseen servant to sweep the floor and lay the fire."
          "The floor is swept and the fire is laid."
          sefa
          "unseen-servant"
      turn
          "shield"
          "The Quarry Path"
          "a steep path under a quarry face, loose stones falling, grey noon"
          "Sefa casts shield as the stones come down at her."
          "The stones do not hurt Sefa."
          sefa
          "shield"
      { turn
            "magic missile"
            "The Reed Ford"
            "a shallow ford between tall reeds, a hulking brute wading in"
            "Sefa casts magic missile at the marsh brute."
            "Sefa strikes the marsh brute with her spell."
            sefa
            "magic-missile" with
          Targets = [ brute ]
          Foe = true }
      { turn
            "healing word"
            "The Burnt Chapel"
            "a roofless chapel, charred pews, Sefa sitting hurt against a pillar"
            "Oddo calls a healing word across the nave to Sefa."
            "Sefa feels better."
            oddo
            "healing-word" with
          Targets = [ sefa ] }
      { turn
            "sleep"
            "The Gate Fire"
            "a night gate with a brazier, a hulking brute on watch beside it"
            "Sefa casts sleep on the marsh brute."
            "Sefa casts her spell at the brute."
            sefa
            "sleep" with
          Targets = [ brute ]
          Foe = true }
      { turn
            "fog cloud"
            "The Sheep Fold"
            "a stone sheep fold on an open hill, a hulking brute at the far wall"
            "Sefa casts fog cloud between us and the marsh brute."
            "The brute loses sight of them."
            sefa
            "fog-cloud" with
          Foe = true } ]

let spec (turn: Turn) : Setup.OpeningSpec =
    { Samples.compass with
        StartName = turn.Place
        StartDescription = turn.Seen
        StartVisual = turn.Seen
        Party =
          [ { Name = "Sefa"
              Pronouns = Some Pronouns.She
              Concept = "a young wizard who copies maps for a living"
              Visual = "slight young woman, black plaited hair, round spectacles, ochre coat with many pockets"
              Description = "curious and a little anxious"
              Class = "wizard"
              Abilities = scores 8 14 12 16 12 10
              Skills = [ Arcana; Investigation ]
              Expertise = []
              Gear = [ weapon "Quarterstaff" "quarterstaff" true ]
              GoldGp = 5 }
            { Name = "Oddo"
              Pronouns = Some Pronouns.He
              Concept = "a broad, cheerful priest of the road"
              Visual = "broad bald man, red beard, patched brown habit over mail, a mace at his belt"
              Description = "humming"
              Class = "cleric"
              Abilities = scores 14 10 14 10 16 12
              Skills = [ Insight; Medicine ]
              Expertise = []
              Gear = [ weapon "Mace" "mace" true; armor "Chain Shirt" "chain-shirt" ]
              GoldGp = 5 } ] }

/// The opening page of a turn: its place and heroes, their spells, and the brute where there is one.
let opening (turn: Turn) : Page =
    let setup =
        Setup.opening (spec turn) |> Result.defaultWith (failwithf "%s: %A" turn.Name)

    let world = Evolve.fold Evolve.empty setup

    let foe =
        { world.Characters[sefa] with
            Id = brute
            Name = "Marsh Brute"
            Kind = NonPlayer
            Attitude = Hostile
            Class = None
            Spells = None
            Concept = "a hulking marsh brute"
            Visual = "a huge stooped grey-green brute with long arms and wet rags"
            Location = world.PartyLocation }

    let events =
        setup
        @ [ SpellsSet(sefa, Set [ "mage-hand"; "light"; "minor-illusion"; "unseen-servant"; "shield"; "magic-missile"; "sleep"; "fog-cloud" ])
            SpellsSet(oddo, Set [ "healing-word" ]) ]
        @ (if turn.Foe then [ CharacterCreated foe ] else [])
        // Somebody for the healing word to heal.
        @ (if turn.Spell = "healing-word" then
               let hp = world.Characters[sefa].Hp
               [ Damaged(sefa, hp.Max - 2, Bludgeoning, "a falling beam", { hp with Current = 2 }) ]
           else
               [])

    { Number = 0
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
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
      Events = events
      Beat = "They arrive."
      Summary = $"They came to {turn.Place}."
      Narration = $"They come to {turn.Place}: {turn.Seen}."
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

/// These words as a model's stream.
let streamed (reply: string) =
    { new Collections.Generic.IAsyncEnumerable<ChatResponseUpdate> with
        member _.GetAsyncEnumerator _ =
            let all =
                (Seq.singleton (ChatResponseUpdate(ChatRole.Assistant, reply))).GetEnumerator()

            { new Collections.Generic.IAsyncEnumerator<ChatResponseUpdate> with
                member _.Current = all.Current
                member _.MoveNextAsync() = ValueTask<bool>(all.MoveNext())
                member _.DisposeAsync() = ValueTask() } }

/// An agent that answers with these words, without a model.
let scripted name (reply: string) =
    let client =
        { new IChatClient with
            member _.GetResponseAsync(_, _, _) =
                Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))

            member _.GetStreamingResponseAsync(_, _, _) = streamed reply

            member _.GetService(_, _) = null
            member _.Dispose() = () }

    Llm.agent client name "" 0.0f

/// The Narrator: its request as play makes it, less `line` when one is given, kept in `asked`, and answered by `inner`.
let narrator (inner: IChatClient option) (line: string option) (asked: Collections.Generic.List<string>) =
    let change (messages: ChatMessage seq) =
        [ for message in messages do
              let text =
                  match line with
                  | Some line ->
                      if not (message.Text.Contains line) then
                          failwith $"the request does not hold the line: {line}"

                      message.Text.Replace("\n\n" + line, "")
                  | None -> message.Text

              asked.Add text
              yield ChatMessage(message.Role, text) ]

    let client =
        { new IChatClient with
            member _.GetResponseAsync(_, _, _) = failwith "the page is streamed"

            member _.GetStreamingResponseAsync(messages, options, ct) =
                let messages = change messages

                match inner with
                | Some inner -> inner.GetStreamingResponseAsync(messages, options, ct)
                | None -> (streamed "(no model)")

            member _.GetService(serviceType, key) =
                match inner with
                | Some inner -> inner.GetService(serviceType, key)
                | None -> null

            member _.Dispose() = () }

    Llm.agent client "narrator" Prompts.narrator 0.9f

let header (turn: Turn) (seed: int) : StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = "spell-looks"
      Title = turn.Name
      Seed = uint64 seed
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

/// Every other call of the turn's own finds no model, as in the tests: code's fallbacks stand.
let silent =
    new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))

let settings =
    match address with
    | Some address -> { Llm.defaults with Endpoint = address }
    | None -> Llm.defaults

/// One turn played: the page, and the Narrator's request.
let play (turn: Turn) (seed: int) (inner: IChatClient option) (line: string option) =
    let cast: PlannedAction =
        { Actor = turn.Actor
          Intent = turn.Input
          Kind = Cast(SpellId turn.Spell, turn.Targets) }

    // One answer that reads as a page's Resolver answer and as a round's.
    let resolved =
        Json.serialize
            {| Turns = ([]: TurnLine list)
               Beat = turn.Beat
               Time = Moments 1
               Ops = ([]: Op list)
               Illustration = { Shot = turn.Shot; Mood = "tense" }
               Summary = turn.Beat |}

    let acted = Json.serialize {| Actions = [ cast ] |}
    let asked = Collections.Generic.List<string>()

    let engine =
        { Shared.create silent settings with
            Notebook = false
            Interpreter = scripted "interpreter" acted
            Orders = scripted "orders" acted
            Resolver = scripted "resolver" resolved
            Narrator = narrator inner line asked }

    let page =
        (Pipeline.turn engine (header turn seed) [ opening turn ] turn.Input ignore CancellationToken.None).Result
        |> Result.defaultWith (failwithf "%s: %A" turn.Name)

    page, asked |> Seq.find (fun text -> text.Contains "Tell it.")

let spellOf (turn: Turn) = (Spells.tryFind turn.Spell).Value
let lineOf (turn: Turn) = CastsSeen.note [ spellOf turn ]

/// The scene brief of a page as play asks for it; `looks` false: as if the page had no cast.
let brief (http: HttpClient) (turn: Turn) (page: Page) (looks: bool) =
    let world = Evolve.ofPages [ opening turn; page ]

    let people = World.present world
    let shot = page.Shot |> Option.defaultValue { Shot = turn.Shot; Mood = "" }

    let asked = if looks then page else { page with Actions = [] }

    (SceneStep.describer http settings asked world shot people CancellationToken.None).Result
    |> Option.map fst
    |> Option.defaultValue "(no brief)"

if check then
    for turn in turns do
        let page, request = play turn 1 None None
        let lines = CastsSeen.note (CastsSeen.onPage page.Actions page.Rolls)
        let rolls = String.Join("; ", page.Rolls |> List.map (sprintf "%A"))
        printfn $"\n=================== {turn.Name} (round {page.Round})"
        printfn $"ROLLS: {rolls.Replace('\n', ' ')}"

        if lines <> lineOf turn then
            printfn $"NO LINE, expected one: '{lines}'"

        printfn $"--- NARRATOR'S REQUEST\n{request}"

        // The other arm, with no model too: its request differs by the line and by nothing else.
        let _, without = play turn 1 None (Some(lineOf turn))

        if without = request || without <> request.Replace("\n\n" + lineOf turn, "") then
            failwith $"{turn.Name}: the arm without the line is not the request less the line"

        printfn "--- WITHOUT THE LINE: the same request less the line, checked"

        // The brief's request, caught before it leaves: no address is called.
        let caught = Collections.Generic.List<string>()

        use keeping =
            new HttpClient(
                { new HttpMessageHandler() with
                    member _.SendAsync(message, ct) =
                        task {
                            match message.Content with
                            | null -> ()
                            | content ->
                                let! body = content.ReadAsStringAsync ct
                                caught.Add body

                            return new HttpResponseMessage(HttpStatusCode.BadRequest)
                        } }
            )

        brief keeping turn page true |> ignore

        use body = JsonDocument.Parse(caught[0])

        printfn "--- BRIEF'S REQUEST"

        for message in body.RootElement.GetProperty("messages").EnumerateArray() do
            if message.GetProperty("role").GetString() = "user" then
                let content = message.GetProperty "content"
                printfn $"{content}"
else
    let out =
        Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "../../.run/spell-looks-670"))

    Directory.CreateDirectory out |> ignore
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let model = Llm.chatClient http settings
    let stamp = DateTime.Now.ToString "MMdd-HHmmss"
    let seed = Random.Shared.Next()
    let order = Random seed
    let read = Path.Combine(out, $"read-{stamp}.md")
    let key = Path.Combine(out, $"key-{stamp}.txt")
    File.WriteAllText(key, $"arm order drawn with seed {seed}\n")

    for turn in turns do
        for time in 1..times do
            let arm looks =
                let line = if looks then None else Some(lineOf turn)
                let page, _ = play turn time (Some model) line
                page.Narration, brief http turn page looks

            let withLine = arm true
            let without = arm false
            let first = order.Next 2 = 0

            let a, b = if first then withLine, without else without, withLine
            let id = $"{turn.Name} {time}"

            File.AppendAllText(
                read,
                $"## {id}\n\nThe player wrote: {turn.Input}\n\n### A\n\nPage: {fst a}\n\nPainter: {snd a}\n\n### B\n\nPage: {fst b}\n\nPainter: {snd b}\n\n"
            )

            let which = if first then "A" else "B"
            File.AppendAllText(key, $"{id}: the line was in {which}\n")
            printfn $"{id} done"

    printfn $"{read}\n{key}"
