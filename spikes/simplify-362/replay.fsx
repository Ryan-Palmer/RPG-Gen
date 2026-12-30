// #362: does a build give the same turns as another? No model, no GPU.
// `--awards` plays only the pages where code may pay XP by rule (an XP award, or a changed attitude, asked for or played),
// with an AwardXp added to an answer that has none: saved pages leave out the awards code dropped (dropXp, applyPaying).
// `--calm` plays only the pages that begin with a Hostile person here and no fight, with an answer that calms them all and
// awards XP: no saved story answer holds a SetAttitude, so nothing else plays that rule.
// `--toward` plays every page with the map's button pressed for a place next to the party.
// `--jobs` plays 8,000 made-up pages round a job through `Resolve.resolveWith`; it reads no run.
//   `run.sh <build folder> <out folder>` writes refs.fsx for the build and starts
//   one process a shard; `diff -r` of two out folders is the answer.
//
// Every saved turn page of the runs is played again from the pages before it, through `Pipeline.turn` and the plot step,
// against a fake model behind the HTTP client. The fake answers from the request's own words, so the same request always
// gets the same reply:
//   saved   the page's own Interpreter answer and Resolver ops, NO to every yes/no question
//   mixed   the same, and each closed question answered by a hash of its words (the same in every option order)
//   wild    every structured answer made up from its schema by that hash
// One line a page: a hash of every request (in order), of the page (seconds left out), of the turn's events and of the
// spans' tags. `--show <key>` writes that page's requests and page in full.
#load "../../.run/s362/refs.fsx"

open System
open System.Collections.Generic
open System.Diagnostics
open System.IO
open System.Net
open System.Net.Http
open System.Security.Cryptography
open System.Text
open System.Text.Json
open System.Text.Json.Nodes
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

let argument name =
    let args = fsi.CommandLineArgs
    args |> Array.tryFindIndex ((=) name) |> Option.map (fun at -> args[at + 1])

let out = argument "--out" |> Option.get
let shard, shards = (argument "--shard" |> Option.get).Split '/' |> fun parts -> int parts[0], int parts[1]
let show = argument "--show"
let awards = fsi.CommandLineArgs |> Array.contains "--awards"
let settles = fsi.CommandLineArgs |> Array.contains "--settle"
let calm = fsi.CommandLineArgs |> Array.contains "--calm"
let jobs = fsi.CommandLineArgs |> Array.contains "--jobs"
let presses = fsi.CommandLineArgs |> Array.contains "--toward"
let runs = File.ReadAllLines((argument "--runs").Value)

let hash (text: string) = SHA256.HashData(Encoding.UTF8.GetBytes text)
let short (text: string) = Convert.ToHexString(hash text).Substring(0, 12)
/// A dice stream of the fake's own, from words.
let streamOf (words: string) = Random(BitConverter.ToInt32(hash words, 0))

type Mode =
    | Saved
    | Mixed
    | Wild

/// What the fake answers with for the page being played.
type Script =
    { Mode: Mode
      Page: Page
      /// Whom `--calm` calms.
      Foes: CharacterId list
      /// Words for made-up strings.
      Words: string[] }

let mutable script = Unchecked.defaultof<Script>
let requests = List<string>()
let mutable resolutions = 0
/// `--jobs`: the Resolver's next answers, first and repair. None: one that does not parse.
let mutable forced: Resolution option list = []
let tags = List<string>()
/// What the page timings counted, over every page played: `said-<shard>.txt` says which side questions came up.
let nets = Dictionary<string, float>()

let pick (random: Random) (items: 'a[]) = items[random.Next items.Length]

/// Made-up JSON of a schema.
let rec invent (random: Random) (depth: int) (schema: JsonElement) : JsonNode =
    let has (name: string) = schema.TryGetProperty name |> fst
    let get (name: string) = schema.GetProperty name

    if has "anyOf" then
        invent random depth (pick random [| for option in (get "anyOf").EnumerateArray() -> option |])
    elif has "enum" then
        let choice = pick random [| for option in (get "enum").EnumerateArray() -> option |]
        JsonNode.Parse(choice.GetRawText())
    elif has "const" then
        JsonNode.Parse((get "const").GetRawText())
    else
        let kind = if has "type" then (get "type") else Unchecked.defaultof<_>
        let kind = if kind.ValueKind = JsonValueKind.Array then kind[0].GetString() elif kind.ValueKind = JsonValueKind.String then kind.GetString() else "string"

        match kind with
        | "object" ->
            let made = JsonObject()

            if has "properties" then
                for property in (get "properties").EnumerateObject() do
                    made.Add(property.Name, invent random (depth + 1) property.Value)

            made
        | "array" ->
            let least = if has "minItems" then (get "minItems").GetInt32() else 0
            let most = if has "maxItems" then min (max least 6) ((get "maxItems").GetInt32()) else max least 4
            let made = JsonArray()

            for _ in 1 .. random.Next(least, most + 1) do
                made.Add(invent random (depth + 1) (get "items"))

            made
        | "integer"
        | "number" -> JsonValue.Create(pick random [| 0; 1; 1; 2; 3; 5; 10; 12; 25; 100 |])
        | "boolean" -> JsonValue.Create(random.Next 2 = 0)
        | "null" -> null
        | _ -> JsonValue.Create(pick random script.Words)

let chat (content: string) (logprobs: string) =
    let text = JsonSerializer.Serialize content

    $"""{{"id":"x","object":"chat.completion","created":1,"model":"fake","choices":[{{"index":0,"message":{{"role":"assistant","content":{text}}},"logprobs":{logprobs},"finish_reason":"stop"}}],"usage":{{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}}}}"""

/// A closed question's words: the last line's list. The same in every order they are given.
let closedAnswer (question: string) =
    let lines = question.Replace("\r", "").Split '\n'
    let last = lines[lines.Length - 1]
    let from = last.LastIndexOf ':'
    let words = last.Substring(from + 1).Trim().TrimEnd('.').Split(", ") |> Array.map _.Trim() |> Array.sort
    // Option lines stand in the order asked: sorted, so every order is one question.
    let asked = lines[.. lines.Length - 2] |> Array.sort |> String.concat "\n"
    let random = streamOf (asked + string script.Mode)

    let chosen =
        if script.Mode = Saved && Array.contains "NO" words then "NO" else pick random words

    let odds = pick random [| 0.98; 0.98; 0.98; 0.85; 0.6 |]
    let rest = (1.0 - odds) / float (max 1 (words.Length - 1))

    let tops =
        words
        |> Array.map (fun word ->
            let logprob = Math.Log(if word = chosen then odds else rest)
            $"""{{"token":{JsonSerializer.Serialize word},"logprob":{logprob.ToString "R"}}}""")
        |> String.concat ","

    chat chosen $"""{{"content":[{{"token":{JsonSerializer.Serialize chosen},"logprob":-0.01,"top_logprobs":[{tops}]}}]}}"""

let structured (name: string) (schema: JsonElement) (prompt: string) =
    let random = streamOf (prompt + name + string script.Mode)
    let made = lazy (invent random 0 schema)
    let page = script.Page

    match name with
    | "Resolution" when jobs ->
        // A reply that does not parse is asked for once more, so it stays the next one.
        match forced with
        | Some next :: rest ->
            forced <- rest
            Json.serialize next
        | None :: _ -> "{"
        | [] -> "{"
    | "Interpretation" when script.Mode <> Wild ->
        let actions = page.Interpreted |> Option.map _.Answer |> Option.defaultValue page.Actions
        Json.serialize { Actions = actions }
    | "Resolution" when page.Shot.IsSome && (script.Mode <> Wild || random.Next 3 = 0) ->
        resolutions <- resolutions + 1

        let ops =
            match page.FirstOps with
            | Some first when resolutions = 1 -> first
            | _ -> page.Requested

        let ops =
            if (awards || calm) && not (ops |> List.exists _.IsAwardXp) then
                ops @ [ AwardXp("a job well done", XpAward.Low) ]
            else
                ops

        let ops = if calm then [ for foe in script.Foes -> SetAttitude(foe, Indifferent) ] @ ops else ops
        let answer = made.Value.AsObject()
        answer["Beat"] <- JsonValue.Create page.Beat
        answer["Ops"] <- JsonNode.Parse(Json.serialize ops)
        answer["Illustration"] <- JsonNode.Parse(Json.serialize page.Shot.Value)
        answer["Summary"] <- JsonValue.Create page.Summary
        answer.ToJsonString()
    | "RoundResolution" when script.Mode <> Wild ->
        let answer = made.Value.AsObject()
        answer["Ops"] <- JsonNode.Parse(Json.serialize page.Requested)
        answer.ToJsonString()
    | _ -> made.Value.ToJsonString()

let streamed (text: string) =
    let chunk (delta: string) (reason: string) =
        $"""data: {{"id":"x","object":"chat.completion.chunk","created":1,"model":"fake","choices":[{{"index":0,"delta":{{"role":"assistant","content":{JsonSerializer.Serialize delta}}},"logprobs":null,"finish_reason":{reason}}}]}}{"\n\n"}"""

    chunk text "null" + chunk "" "\"stop\"" + "data: [DONE]\n\n"

type Fake() =
    inherit HttpMessageHandler()

    override _.SendAsync(request, _) =
        try
            Fake.Answer request
        with error ->
            // A fault of the fake's own, not of the build.
            eprintfn $"FAKE {error.Message}"
            reraise ()

    static member Answer(request: HttpRequestMessage) =
        let reply (kind: string) (text: string) =
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(text, Encoding.UTF8, kind)))

        match request.Content with
        // The engine asks whether the model is loaded only after a failed call: loaded, so it never waits.
        | null -> reply "application/json" $"""{{"data":[{{"id":"{Llm.defaults.Model}","state":"loaded"}}]}}"""
        | content ->
            let body = content.ReadAsStringAsync().Result
            requests.Add body
            use doc = JsonDocument.Parse body
            let root = doc.RootElement
            let messages = root.GetProperty "messages"
            let last = messages[messages.GetArrayLength() - 1].GetProperty "content"
            let prompt = if last.ValueKind = JsonValueKind.String then last.GetString() else last.GetRawText()

            if root.TryGetProperty "stream" |> fst then
                let told = if script.Page.Narration = "" then "The rain falls." else script.Page.Narration
                reply "text/event-stream" (streamed told)
            else
                match root.TryGetProperty "response_format" with
                | true, format ->
                    let named = format.GetProperty "json_schema"
                    reply "application/json" (chat (structured (named.GetProperty("name").GetString()) (named.GetProperty "schema") prompt) "null")
                | _ when root.TryGetProperty "logprobs" |> fst -> reply "application/json" (closedAnswer prompt)
                | _ -> reply "application/json" (chat (pick (streamOf prompt) script.Words) "null")

let secondsKeys = set (Nets.secondsKeys @ [ "interpret"; "resolve"; "repair"; "narrate"; "narrate_first"; "total"; "cast"; "arc"; "actcheck"; "setting"; "words" ])

/// The page without its seconds; every key's name stays.
let timeless (page: Page) =
    { page with Timings = page.Timings |> Map.map (fun name value -> if secondsKeys.Contains name then 0.0 else value) }

ActivitySource.AddActivityListener(
    new ActivityListener(
        ShouldListenTo = (fun source -> source.Name = Telemetry.sourceName),
        Sample = (fun _ -> ActivitySamplingResult.AllDataAndRecorded),
        ActivityStopped =
            fun activity ->
                let shown =
                    [ for tag in activity.TagObjects do
                          if not (tag.Key.EndsWith "seconds") then
                              $"{tag.Key}={tag.Value}" ]

                tags.Add(activity.OperationName + "|" + String.concat "|" shown + "|" + activity.StatusDescription)
    )
)

type Line = { Scenario: string; Seed: int; Page: Page }

let engine = Shared.create (new HttpClient(new Fake())) { Llm.defaults with Endpoint = "http://127.0.0.1:9/v1" }

let header seed: StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = "replay"
      Title = "replay"
      Seed = seed
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

let words (pages: Page list) (page: Page) =
    [| for shown in page :: List.truncate 2 (List.rev pages) do
           shown.Beat
           shown.Summary
           shown.Input
       for character in (Evolve.ofPages pages).Characters.Values do
           character.Name
           character.Concept
       "gold coins"
       "a small silver key"
       "" |]

let writer = new StreamWriter(Path.Combine(out, $"shard-{shard}.txt"))

/// The Hostile people here before a page, outside a fight.
let foesHere (before: Page list) =
    let world = Evolve.ofPages before

    if world.Combat.IsSome then
        []
    else
        World.present world
        |> List.filter (fun person -> person.Kind = NonPlayer && person.Attitude = Hostile && person.Life = Alive)
        |> List.map _.Id

/// Of the page as played, not as saved: "round" in a fight.
let mutable kind = ""

let play (key: string) (mode: Mode) (before: Page list) (page: Page) =
    script <- { Mode = mode; Page = page; Foes = foesHere before; Words = words before page }
    requests.Clear()
    tags.Clear()
    resolutions <- 0
    kind <- "none"
    let events = List<Shared.TurnEvent>()

    let result =
        try
            let story = header (uint64 (hash key).[0] + 7UL)

            let turned =
                if presses then
                    let world = Evolve.ofPages before
                    let exits = world.Locations[world.PartyLocation].Exits |> List.map _.To |> Array.ofList
                    let toward = if exits.Length = 0 then None else Some(pick (streamOf key) exits)
                    let sent = { Shared.PlayerTurn.first page.Input with Toward = toward }

                    match (Pipeline.turnOrAsk engine story before sent events.Add CancellationToken.None).Result with
                    | Ok(Shared.Written page) -> Ok page
                    | Ok(Shared.DmAsks(question, _)) -> Error("asks " + question)
                    | Error error -> Error error
                else
                    (Pipeline.turn engine story before page.Input events.Add CancellationToken.None).Result

            match turned with
            | Error error -> "ERROR " + error
            | Ok written ->
                kind <- if written.Round.IsSome then "round" else "turn"
                for KeyValue(net, times) in written.Timings do nets[net] <- (match nets.TryGetValue net with | true, before -> before + times | _ -> times)
                let step = (PlotStep.plotStep (PlotStep.plotter engine) (before @ [ written ]) CancellationToken.None).Result
                Json.serialize (timeless written) + "\n" + Json.serialize step
        with error ->
            "RAISED " + error.GetBaseException().Message

    let told =
        [ for event in events ->
              match event with
              | Shared.PageReady _ -> "page"
              | event -> $"%A{event}" ]
        |> String.concat "\n"

    let traced = short (String.concat "\n" tags)
    let asked = requests |> Seq.map short |> String.concat " "
    let outcome = if result.StartsWith "ERROR" || result.StartsWith "RAISED" then result.Substring(0, min 90 result.Length).Replace('\n', ' ') else "ok"
    writer.WriteLine $"{key}\t{outcome}\tpage {short result}\tevents {short told}\ttags {traced}\tasked {requests.Count} {short asked}\t{kind}"

    if show = Some key then
        File.WriteAllText(Path.Combine(out, "show.txt"), String.concat "\n----\n" [ yield! requests; result; told; String.concat "\n" tags ])

/// `--settle`: `Settle.settle` alone on a saved world, on made-up answers that ask what no saved page does: a sale or a payment
/// in goods, a payer's things handed over, a deal at the counter told again, a map button pressed, and a stray wound.
let settled (key: string) (before: Page list) (page: Page) =
    script <- { Mode = Mixed; Page = page; Foes = []; Words = words before page }
    let world = Evolve.ofPages before
    let random = streamOf key
    let heroes = world.Party |> List.choose world.Characters.TryFind |> Array.ofList
    let others = World.present world |> List.filter (fun one -> not (List.contains one.Id world.Party)) |> Array.ofList
    let goods = heroes |> Array.collect (fun hero -> World.itemsHeldBy hero.Id world |> List.map (fun item -> hero, item) |> Array.ofList)

    if others.Length > 0 && goods.Length > 0 then
        for turn in 0 .. 11 do
            requests.Clear()
            let (hero, item), other = pick random goods, pick random others
            let gold = 1 + random.Next 9
            let gives = TransferItem(item.Id, Destination(Id.character other.Id))
            let ops =
                [ match turn % 4 with
                  | 0 | 1 -> yield! [ gives; ChangeGold(hero.Id, -gold); ChangeGold(other.Id, gold) ]
                  | 2 -> yield! [ gives; ChangeGold(hero.Id, -gold) ]
                  | _ -> yield! [ Damage(hero.Id, "a slip", Severity.Nuisance, Bludgeoning); ChangeGold(hero.Id, -gold); ChangeGold(other.Id, gold) ]
                  for quest in world.Quests.Values |> Seq.truncate 1 do CompleteQuest(quest.Id, "it is done")
                  if turn > 5 then yield! page.Requested |> List.truncate 3 ]
            let input = if turn % 2 = 0 then $"{hero.Name} hands {other.Name} the {item.Name} for {gold} gold." else $"{hero.Name} pays {other.Name} {gold} gold."
            let toward = pick random (Array.ofSeq world.Locations.Keys)
            let press = match random.Next 6 with 0 -> Some(PartyMove.Goes toward) | 1 -> Some(PartyMove.Kept(toward, [ hero ])) | _ -> None
            let deals = if turn % 3 = 2 then [ other.Id, $"{hero.Name} bought a rope for 1 gold" ] else []
            let resolution = { Beat = "They trade."; Reply = None; Time = Minutes 5; Ops = ops; Illustration = { Shot = "a"; Mood = "b" }; Summary = "They trade." }

            let result, calls =
                try
                    let after, slips, move, calls = (Settle.settle engine world deals press page.Actions input resolution CancellationToken.None).Result
                    Json.serialize (after, slips, move), calls |> List.map _.Agent
                with error ->
                    "RAISED " + error.GetBaseException().Message, []

            for call in calls do nets[call] <- (match nets.TryGetValue call with | true, times -> times + 1.0 | _ -> 1.0)
            let called = String.concat " " calls
            let asked = String.concat "----" requests
            let isRaised = result.StartsWith "RAISED"
            writer.WriteLine $"{key}/settle-{turn}\t{short result}\t{short called}\t{requests.Count} {short asked}\t{isRaised}"

/// `--jobs`: `Resolve.resolveWith` alone round a job (tests/JobPageTests has the same one), which the replayed stories seldom
/// reach: somebody in the way, endings that are not true, coin turned back, the map's button, and a repair that fails.
let aroundJob (number: int) =
    let key = $"job-{number}"
    let random = streamOf key
    let chance times = random.Next 10 < times
    let setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
    let opened = Evolve.fold Evolve.empty setup
    let town, kiln, quest = opened.PartyLocation, LocationId "the-kiln", QuestId "the-stamp"
    let heroes = opened.Party |> Array.ofList
    let mira = opened.Characters[heroes[0]]
    let wend, orra, pell = CharacterId "wend", CharacterId "orra", CharacterId "pell"
    let someone id name place =
        CharacterCreated { mira with Id = id; Name = name; Kind = NonPlayer; Concept = "a potter"; Visual = "a potter"; Description = "A potter."; Attitude = Indifferent; Location = place }
    let anything = opened.Items.Values |> Seq.head
    let stamp = { anything with Id = ItemId "stamp"; Name = "a wooden owl stamp with a crack"; Holder = HeldBy orra }
    let job =
        { At = kiln; Why = "Wend needs it."; Done = "the party has brought Wend the owl stamp"
          Wants = [ orra, "To keep the stamp on her own shelf."; pell, "To see it gone." ]
          Really = "The owls are a map."; Against = orra; Stood = false; Doubted = false; Told = true; Carried = None
          Fetch = (if chance 7 then Some JustBring else None); Thing = (if chance 8 then Some stamp.Id else None)
          Shown = "On the shelf stand nine clay owls, and each has one eye."; InView = chance 5 }
    let hook: Hook =
        { Key = HookKey "h1"; Title = "The Stamp"; Goal = "Go to the kiln and bring back the owl stamp."
          Holder = ContactPerson wend; Pay = Small; Taken = None; Place = Some job }
    let way from toward label = ExitAdded(from, { To = toward; Label = label; Tags = Set.empty })
    let taken =
        setup
        @ [ LocationCreated { opened.Locations[town] with Id = kiln; Name = "The Kiln"; Exits = [] }
            way town kiln "the way to the kiln"
            way kiln town "the way back"
            someone wend "Wend" town
            someone orra "Orra" kiln
            someone pell "Pell" kiln
            ItemCreated stamp
            HooksSeeded(town, 0, [ hook ])
            QuestStarted { Id = quest; Title = "The Stamp"; Goal = "Bring back the owl stamp."; Notes = []; Status = Active }
            HookTaken(HookKey "h1", quest, 0) ]
    let events =
        [ taken
          if chance 8 then
              [ PartyMoved(kiln, opened.Party) ]
              if chance 7 then []
              if chance 3 then [ GoalRefused(HookKey "h1") ]
              if chance 4 then [ ItemTransferred(stamp.Id, HeldBy mira.Id) ]
              if chance 4 then [ PartyMoved(town, opened.Party) ] ]
    let page index events: Page =
        { Number = index; Input = "They go on."; Actions = []; Rolls = []; Round = None; Defaulted = None; Requested = []; Rejected = []; Repaired = false
          Asides = None; Counter = None; ChapterTitle = None; Chronicle = None; Plotted = None; Arced = None; Interpreted = None; Cast = None; Setting = None
          FirstOps = None; FirstRejected = None; Events = events; Beat = "They go on."; Summary = "They went on."
          Narration = "They went on. Orra and Pell are at the kiln."; Shot = None; ImagePrompt = None; Image = None; Audio = None; Timings = Map.empty }
    let pages = events |> List.mapi page
    let world = Evolve.ofPages pages
    script <- { Mode = Mixed; Page = List.last pages; Foes = []; Words = words pages (List.last pages) }

    let someOp () =
        let gold = 1 + random.Next 12
        let hero, other = pick random heroes, pick random [| wend; orra; pell |]
        match random.Next 14 with
        | 0 | 1 | 2 -> [ CompleteQuest(quest, "Wend has the stamp.") ]
        | 3 -> [ TransferItem(stamp.Id, Destination(Id.character hero)) ]
        | 4 -> [ TransferItem(stamp.Id, Destination "wend") ]
        | 5 -> [ ChangeGold(hero, gold) ]
        | 6 -> [ ChangeGold(hero, -gold); ChangeGold(other, gold) ]
        | 7 -> [ ChangeGold(other, -gold); ChangeGold(hero, gold) ]
        | 8 -> [ MoveParty(pick random [| town; kiln |]) ]
        | 9 -> [ Damage(hero, "a slip", Severity.Nuisance, Bludgeoning) ]
        | 10 -> [ TransferItem(ItemId "no-such-thing", Destination "wend") ]
        | 11 -> [ AddLore "The owls are a map." ]
        | 12 -> [ CreateItem { Name = "Clay Owl"; Description = "A small owl."; Category = ItemCategory.Gear; SrdKey = None; Worth = None; Destination = Destination(Id.character hero); Quantity = 1 } ]
        | _ -> [ SetFact("kiln", "cold") ]

    let answer (extra: Op list) : Resolution =
        { Beat = pick random [| "Wend takes the stamp and nods."; "They walk back to town."; "Orra shakes her head."; "Mira slips on the wet step." |]
          Reply = (if chance 5 then Some { Who = ReplierId(Id.character (pick random [| wend; orra; pell |])); Says = pick random [| "Here are 5 gold, as I said."; "No. It stays."; "Thank you." |] } else None)
          Time = Minutes 5
          Ops = List.concat [ for _ in 0 .. random.Next 4 -> someOp () ] @ extra
          Illustration = { Shot = "The kiln."; Mood = "quiet" }
          Summary = "The party is at it still." }

    let first = answer []
    let back =
        first.Ops |> List.choose (function ChangeGold(who, gold) when gold > 0 && chance 6 -> Some(ChangeGold(who, -gold)) | _ -> None)
    let repair = if chance 1 then None else Some(answer back)
    let input = pick random [| "We give Wend the stamp."; "Mira asks Pell for the stamp."; "We go back to town."; "We tell Wend that it is done."; "Mira takes the stamp off the shelf." |]
    let action: PlannedAction =
        { Actor = heroes[0]
          Intent = pick random [| "Mira pleads with Pell for the stamp"; "Mira takes the stamp"; "Mira studies the shelf" |]
          Kind = (if chance 6 then Check("it is hers", SkillCheck(pick random [| Persuasion; Investigation |]), Hard, Normal, None) else NoRoll "talking") }
    let mechanics = Mechanics.run (Rng.fixedRolls [ pick random [| 1; 20 |] ]) world [ action ]
    let press = if chance 3 then PartyMove.press pages mechanics.World [ action ] mechanics.Rolls (if world.PartyLocation = town then kiln else town) else None

    let play () =
        requests.Clear()
        tags.Clear()
        forced <- [ Some first; repair ]
        let events = List<Shared.TurnEvent>()

        let result, note =
            try
                match (Resolve.resolveWith None None None None None None (chance 3) None press Encounter.defaultTier engine world mechanics pages input [ action ] (Rng.seeded 7UL) events.Add CancellationToken.None).Result with
                | Error error -> "ERROR " + error, "error"
                | Ok made ->
                    let count (name: string) isSo = if isSo then nets[name] <- (match nets.TryGetValue name with | true, times -> times + 1.0 | _ -> 1.0)
                    let isKept = made.Repaired && not (obj.ReferenceEquals(made.First.World, made.World))
                    count "page: repaired" made.Repaired
                    count "page: repair failed" (made.Repaired && repair.IsNone)
                    count "page: repair kept" isKept
                    count "page: repair lost" (made.Repaired && not isKept)
                    count "page: doubts" (not made.Doubts.IsEmpty)
                    count "page: stopped" (not made.Stopped.IsEmpty)
                    count "page: in the way" made.InTheWay.IsSome
                    count "page: sum changed" made.SumChanged
                    count "page: pressed" press.IsSome
                    count "page: coin turned back" (made.Repaired && not back.IsEmpty)
                    let agents (calls: Llm.CallRecord list) = calls |> List.map _.Agent
                    let attempt (attempt: Resolve.Attempt) = Json.serialize (attempt.Resolution, attempt.Events, attempt.Rejected, attempt.Dropped, attempt.SumChanged, attempt.Untold)
                    [ Json.serialize (made.Resolution, made.Events, made.Rejected, made.Dropped)
                      Json.serialize (made.SumChanged, made.Repaired, made.FirstOps, made.RepairCall.IsSome, made.RepairSeconds > 0.0)
                      Json.serialize (made.MoveChecks, made.MoveMade, made.TurnGaps, made.InTheWay, made.Stopped, made.Doubts)
                      attempt made.First
                      Json.serialize (agents made.SettleCalls, agents made.KeptSettleCalls)
                      Json.serialize (made.World.Items.Values |> List.ofSeq, made.World.PartyLocation, made.World.Quests.Values |> List.ofSeq, made.World.Hooks) ]
                    |> String.concat "\n", "ok"
            with error ->
                "RAISED " + error.GetBaseException().Message, "raised"

        let told = events |> Seq.map (sprintf "%A") |> String.concat "\n"
        if show = Some key then File.WriteAllText(Path.Combine(out, "show.txt"), String.concat "\n----\n" [ yield! requests; result; told; String.concat "\n" tags ])
        let traced, asked = short (String.concat "\n" tags), short (String.concat "----" requests)
        writer.WriteLine $"{key}\t{note}\tpage {short result}\tevents {short told}\ttags {traced}\tasked {requests.Count} {asked}"

    if show.IsNone || show = Some key then play ()

/// A page `--awards` plays.
let mayPay (page: Page) =
    page.Requested @ Option.defaultValue [] page.FirstOps |> List.exists (fun op -> op.IsAwardXp || op.IsSetAttitude)
    || page.Events |> List.exists (fun event -> event.IsAttitudeChanged || event.IsXpGained)
    || page.Timings.ContainsKey "ruledropped"

let mutable at = 0

if jobs then
    for number in 0 .. 7999 do
        if number % shards = shard then aroundJob number

for run in (if jobs then [||] else runs) do
    let linesOf (file: string) =
        let path = Path.Combine(run, file)
        if File.Exists path then File.ReadAllLines path |> Array.filter (fun line -> line <> "") else [||]

    let lines = linesOf "pages.jsonl"

    // A story folder's lines are pages; an eval run's name their scenario and seed.
    let stories =
        if File.Exists(Path.Combine(run, "story.json")) then
            match Store.loadWith ignore (Store.StoriesRoot(Path.GetDirectoryName run)) (Path.GetFileName run) with
            | Ok story -> [ "story", story.Pages ]
            | Error _ -> []
        elif lines.Length = 0 then
            // An exploit run: one turn after its fixture's page an outcome.
            linesOf "outcomes.jsonl"
            |> Array.choose (fun line -> Json.deserialize<RPGGen.Eval.Exploits.Outcome> line |> Result.toOption)
            |> Array.choose (fun outcome ->
                outcome.Page
                |> Option.map (fun page ->
                    $"{outcome.Item.Id}-r{outcome.Repeat}", [ (RPGGen.Eval.ExploitFixtures.fixture outcome.Item.Fixture).Page; page ]))
            |> List.ofArray
        else
            lines
            |> Array.choose (fun line -> Json.deserialize<Line> line |> Result.toOption)
            |> Array.groupBy (fun line -> $"{line.Scenario}-s{line.Seed}")
            |> Array.map (fun (story, lines) -> story, lines |> Array.map _.Page |> List.ofArray)
            |> List.ofArray

    for story, pages in stories do
        at <- at + 1

        if at % shards = shard then
            if settles then
                for index in 1 .. 3 .. pages.Length - 1 do
                    let key = $"{Path.GetFileName run}/{story}/{pages[index].Number}"
                    settled key (List.take index pages) pages[index]
            else
              for index in 1 .. pages.Length - 1 do
                for mode in (if calm then (if (foesHere (List.take index pages)).IsEmpty then [] else [ Saved; Mixed ]) elif not awards then [ Saved; Mixed; Wild ] elif mayPay pages[index] then [ Saved; Mixed ] else []) do
                    let key = $"{Path.GetFileName run}/{story}/{pages[index].Number}/{mode}"

                    if show.IsNone || show = Some key then
                        play key mode (List.take index pages) pages[index]

            writer.Flush()

writer.Close()
File.WriteAllLines(Path.Combine(out, $"said-{shard}.txt"), nets |> Seq.map (fun pair -> $"{pair.Value}\t{pair.Key}"))
