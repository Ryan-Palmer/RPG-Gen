/// A saved mechanics run played again through this build's code, with no model (#582, docs/design/mechanics-sheet.md section 10).
/// A stand-in answers in the model's place, from what the run saved. A run that kept its calls (`Recorder`) has every answer. An
/// older one has the Interpreter's and the Resolver's in its pages, and the closed questions' only by what came of them: `find`
/// tries the answers in the build that played the run, until its log comes out again.
/// Start both commands as `dotnet <folder>/RPGGen.Eval.dll ...`: the queue for the graphics card (`gpu.sh`) counts each
/// process named RPGGen.Eval.exe as a run with the model.
module RPGGen.Eval.MechanicsReplay

open System
open System.Collections.Concurrent
open System.IO
open System.Net
open System.Net.Http
open System.Security.Cryptography
open System.Text
open System.Text.Json
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

/// What a request asks for.
type Form =
    /// One word, read by its odds.
    | Word
    /// An answer in a schema, by its name.
    | Shape of schema: string
    | Prose

/// One call and its answer.
type Call =
    {
        Form: Form
        /// The hash of the whole request.
        Body: string
        /// The same for a question in either order of its words.
        Question: string
        /// The end of the question, for a reader.
        Asks: string
        /// The text; for one word, the first token's odds as JSON.
        Answer: string
    }

/// The answers of one page.
type PageCalls =
    {
        Id: string
        Repeat: int
        Page: int
        /// The player's words: two lines of one file may have the same id.
        Input: string
        Calls: Call list
        /// The build that played the page gives its log again with these answers.
        Fits: bool
        /// What does not fit.
        Off: string list
        /// The scene the page was played in.
        Scene: string
    }

let private hash (text: string) =
    SHA256.HashData(Encoding.UTF8.GetBytes(text.Replace(@"\r\n", @"\n").Replace("\r\n", "\n")))
    |> Convert.ToHexString
    |> _.Substring(0, 16)

let sceneHash (page: Page) = hash (Json.serialize page)

let private textOf (node: JsonNode | null) =
    match node with
    | null -> ""
    | :? JsonValue as value ->
        match value.TryGetValue<string>() with
        | true, NonNull text -> text
        | _ -> ""
    | node -> node.ToJsonString()

let private (|Field|_|) (name: string) (node: JsonNode | null) =
    match node with
    | :? JsonObject as fields -> Option.ofObj fields[name]
    | _ -> None

let private items (node: JsonNode | null) =
    match node with
    | :? JsonArray as values -> values |> Seq.choose Option.ofObj |> Seq.toList
    | _ -> []

/// A request without its answer, its system text and user text, and the schema it asks for.
let private read (body: string) =
    let root = JsonNode.Parse body

    let texts (role: string) =
        match root with
        | Field "messages" messages ->
            items messages
            |> List.choose (fun message ->
                match message with
                | Field "role" who when textOf who = role ->
                    match message with
                    | Field "content" content -> Some(textOf content)
                    | _ -> None
                | _ -> None)
            |> String.concat "\n"
        | _ -> ""

    let system, user = texts "system", texts "user"

    let form, schema =
        match root with
        | Field "response_format" (Field "json_schema" shape) ->
            (match shape with
             | Field "name" name -> Shape(textOf name)
             | _ -> Shape ""),
            (match shape with
             | Field "schema" schema -> Some schema
             | _ -> None)
        | Field "logprobs" _ -> Word, None
        | _ -> Prose, None

    let words = Regex.Split(user, @"\W+") |> Array.sort |> String.concat " "

    { Form = form
      Body = hash body
      Question = hash (system + "\n" + words)
      Asks = user.Substring(max 0 (user.Length - 240))
      Answer = "" },
    system,
    user,
    schema

/// A chat completion that says `text`; `odds`: of its first token.
let private completion (text: string) (odds: Map<string, float> option) =
    let choice =
        JsonObject(
            [ "index", JsonValue.Create 0 :> JsonNode | null
              "finish_reason", JsonValue.Create "stop"
              "message",
              JsonObject(
                  [ "role", JsonValue.Create "assistant" :> JsonNode | null; "content", JsonValue.Create text ]
                  |> Seq.map Collections.Generic.KeyValuePair
              ) ]
            |> Seq.map Collections.Generic.KeyValuePair
        )

    odds
    |> Option.iter (fun odds ->
        let top =
            [| for KeyValue(token, chance) in odds ->
                   {| token = token
                      logprob = log (max 1e-12 chance) |} |]

        choice["logprobs"] <-
            JsonSerializer.SerializeToNode {| content = [| {| token = text; top_logprobs = top |} |] |})

    JsonObject(
        [ "id", JsonValue.Create "saved" :> JsonNode | null
          "object", JsonValue.Create "chat.completion"
          "created", JsonValue.Create 0
          "model", JsonValue.Create Llm.defaults.Model
          "choices", JsonArray(choice)
          "usage",
          JsonSerializer.SerializeToNode
              {| prompt_tokens = 1
                 completion_tokens = 1
                 total_tokens = 2 |} ]
        |> Seq.map Collections.Generic.KeyValuePair
    )
        .ToJsonString()

let private streamed (text: string) =
    let chunk (delta: obj) (finish: string | null) =
        JsonSerializer.Serialize
            {| id = "saved"
               object = "chat.completion.chunk"
               created = 0
               model = Llm.defaults.Model
               choices =
                [| {| index = 0
                      delta = delta
                      finish_reason = finish |} |] |}

    $"""data: {chunk {| role = "assistant"; content = text |} null}{"\n\n"}data: {chunk {| |} "stop"}{"\n\n"}data: [DONE]{"\n\n"}"""

let private oddsOf (answer: string) = Json.deserialize<Map<string, float>> answer |> Result.defaultValue Map.empty

/// A question's lettered answers: they change places between its two orders, so an answer is known by its words.
let private lettered (text: string) =
    [ for found in Regex.Matches(text, @"(?m)^\W*([A-V])[\.\):] +(.+)$") ->
          found.Groups[1].Value, found.Groups[2].Value.Trim() ]

/// The odds of a certain answer.
let private sure (word: string) =
    let first = AnswerWords.firstTokens.TryFind word |> Option.defaultValue word
    Json.serialize (Map [ first, 1.0 ])

/// Odds that no answer holds.
let private unsure = "{}"

/// The model's place: `answer` is asked for each request, and each call is kept in `calls`.
type private StandIn(answer: Call -> string -> JsonNode option -> string, calls: ConcurrentQueue<Call * string>) =
    inherit HttpMessageHandler()

    override _.SendAsync(request, ct) =
        task {
            match request.Content with
            | null -> return new HttpResponseMessage(HttpStatusCode.NotFound)
            | content ->
                let! body = content.ReadAsStringAsync ct
                let call, system, user, schema = read body
                let said = answer call (system + "\n" + user) schema
                calls.Enqueue({ call with Answer = said }, system + "\n" + user)

                let text, kind =
                    match call.Form with
                    | Word -> completion "" (Some(oddsOf said)), "application/json"
                    | Shape _ -> completion said None, "application/json"
                    | Prose -> streamed said, "text/event-stream"

                return
                    new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(text, Encoding.UTF8, kind))
        }

/// Between the engine and the model: keeps each call with its answer, so that a later build can play the run again.
type Recorder(inner: HttpMessageHandler) =
    inherit DelegatingHandler(inner)

    let calls = ConcurrentQueue<Call>()

    /// The calls since the last time.
    member _.Take() =
        let taken = List.ofSeq calls
        calls.Clear()
        taken

    member private _.Send(request, ct) = base.SendAsync(request, ct)

    override this.SendAsync(request, ct) =
        task {
            match request.Content with
            | null -> return! this.Send(request, ct)
            | content ->
                let! body = content.ReadAsStringAsync ct
                let! response = this.Send(request, ct)
                let call, _, _, _ = read body

                match call.Form with
                // The narration is on the page, and reading it here would hold it back.
                | Prose ->
                    calls.Enqueue call
                    return response
                | form when response.IsSuccessStatusCode ->
                    do! response.Content.LoadIntoBufferAsync()
                    let! text = response.Content.ReadAsStringAsync ct

                    let choice =
                        match JsonNode.Parse text with
                        | Field "choices" choices -> items choices |> List.tryHead
                        | _ -> None

                    let answer =
                        match form, choice with
                        | Word, Some(Field "logprobs" (Field "content" tokens)) ->
                            match items tokens |> List.tryHead with
                            | Some(Field "top_logprobs" tops) ->
                                [ for top in items tops do
                                      match top, top with
                                      | Field "token" token, Field "logprob" chance ->
                                          textOf token, exp (chance.GetValue<float>())
                                      | _ -> () ]
                                |> Map.ofList
                                |> Json.serialize
                            | _ -> unsure
                        | Shape _, Some(Field "message" (Field "content" said)) -> textOf said
                        | _ -> ""

                    calls.Enqueue { call with Answer = answer }
                    return response
                | _ -> return response
        }

// ---------- The answers that a page holds ----------

let private spoken = Regex(@"^(?s)(.*?)\s*([^.“”]+?) says: “([^”]*)”\s*$")

/// The Resolver's answer as the page has it.
let private resolutionOf (before: World) (page: Page) (ops: Op list) : Resolution =
    let beat, reply =
        match spoken.Match page.Beat with
        | found when found.Success ->
            before.Characters.Values
            |> Seq.tryFind (fun one -> one.Name = found.Groups[2].Value.Trim())
            |> function
                | Some one ->
                    found.Groups[1].Value,
                    Some
                        { Who = ReplierId(Id.character one.Id)
                          Says = found.Groups[3].Value }
                | None -> page.Beat, None
        | _ -> page.Beat, None

    let time =
        page.Events
        |> List.tryPick (function
            | TimeAdvanced minutes -> Some(Minutes minutes)
            | SecondsPassed seconds -> Some(Moments seconds)
            | _ -> None)

    { Beat = beat
      Reply = reply
      Time = time |> Option.defaultValue (Moments 30)
      Ops = ops
      Illustration = page.Shot |> Option.defaultValue { Shot = ""; Mood = "" }
      Summary = page.Summary }

let private enumIn (name: string) (schema: JsonNode option) =
    let rec find (node: JsonNode) : string list =
        match node with
        | :? JsonObject as fields ->
            match node with
            | Field "enum" values -> items values |> List.map textOf
            | _ -> fields |> Seq.choose (fun pair -> Option.ofObj pair.Value) |> Seq.toList |> List.collect find
        | node -> items node |> List.collect find

    let rec under (node: JsonNode) : string list =
        match node with
        | Field name found -> find found
        | :? JsonObject as fields ->
            fields |> Seq.choose (fun pair -> Option.ofObj pair.Value) |> Seq.toList |> List.collect under
        | node -> items node |> List.collect under

    schema |> Option.map under |> Option.defaultValue [] |> List.distinct

let private roundOf (page: Page) (ops: Op list) (before: World) (schema: JsonNode option) : RoundResolution =
    let whole = resolutionOf before page ops

    { Turns =
        enumIn "Turn" schema
        |> List.map (fun turn ->
            { Turn = TurnId turn
              Line = whole.Beat })
      Reply = whole.Reply
      Ops = ops
      Illustration = whole.Illustration
      Summary = whole.Summary }

/// The orders of a round as the combat Interpreter writes them.
let private ordersOf (actions: PlannedAction list) : Orders.RoundOrders =
    let order (action: PlannedAction) kind : Orders.Order =
        { Actor = MemberId(Id.character action.Actor)
          Intent = action.Intent
          Kind = kind }

    let target who = TargetId(Id.character who)
    let fighter who = FighterId(Id.character who)

    let one (action: PlannedAction) =
        match action.Kind with
        | Attack(whom, weapon) -> Some(Orders.OrderKind.Attack(target whom, weapon))
        | UseFeature(feature, whom) ->
            let blow =
                actions
                |> List.tryPick (fun other ->
                    match other.Kind with
                    | Attack(whom, weapon) when other.Actor = action.Actor -> Some(target whom, weapon)
                    | _ -> None)

            Some(
                Orders.OrderKind.UseFeature(feature, Option.map fighter whom, Option.map fst blow, Option.bind snd blow)
            )
        | Cast(spell, whom) -> Some(Orders.OrderKind.Cast(spell, List.map fighter whom))
        | Check(reason, check, difficulty, _, _) -> Some(Orders.OrderKind.Check(reason, check, difficulty))
        | Contest(check, whom, opposing) -> Some(Orders.OrderKind.Contest(check, target whom, opposing))
        | Dodge reason -> Some(Orders.OrderKind.Dodge reason)
        | Yield words -> Some(Orders.OrderKind.Yield words)
        | NoRoll words -> Some(Orders.OrderKind.Talk words)
        | Impossible reason -> Some(Orders.OrderKind.Impossible reason)
        | _ -> None

    { Orders =
        actions
        |> List.choose (fun action -> one action |> Option.map (order action))
        // A feature with a blow is one order.
        |> List.fold
            (fun kept next ->
                let withBlow (order: Orders.Order) =
                    match order.Kind with
                    | Orders.OrderKind.UseFeature(_, _, Some _, _) -> order.Actor = next.Actor
                    | _ -> false

                if next.Kind.IsAttack && List.exists withBlow kept then kept else kept @ [ next ])
            []
      Leave =
        actions
        |> List.tryPick (fun action ->
            match action.Kind with
            | Flee toward -> Some(ExitId(Id.location toward))
            | _ -> None) }

/// The saved answer to one of the two great questions; None for any other. `sent`: how many of this shape came before.
let private written (before: World) (page: Page) (sent: int) (name: string) (schema: JsonNode option) =
    let heard = page.Interpreted |> Option.map _.Answer |> Option.defaultValue page.Actions

    let ops =
        match page.FirstOps with
        | Some first when page.Repaired && sent = 0 -> first
        | _ -> page.Requested

    match name with
    | "Interpretation" -> Some(Json.serialize { Interpretation.Actions = heard })
    | "RoundOrders" -> Some(Json.serialize (ordersOf heard))
    | "Resolution" when page.Round.IsSome || not (enumIn "Turn" schema).IsEmpty ->
        Some(Json.serialize (roundOf page ops before schema))
    | "Resolution" -> Some(Json.serialize (resolutionOf before page ops))
    | _ -> None

let private orNull (node: JsonNode) : JsonNode | null = node

/// Every way to fill a schema by its closed words, the emptiest first: no words where words are free, or one of `hints`; no
/// list, a list of each, or of all.
let rec private fills (hints: string list) (root: JsonNode) (schema: JsonNode) : JsonNode list =
    let value (text: string) = JsonValue.Create text :> JsonNode

    match schema with
    | Field "$ref" path ->
        (textOf path).TrimStart('#', '/').Split('/')
        |> Array.fold
            (fun (at: JsonNode option) name ->
                at
                |> Option.bind (fun at ->
                    match at with
                    | Field name next -> Some next
                    | _ -> None))
            (if textOf path = "#" then None else Some root)
        |> Option.map (fills hints root)
        |> Option.defaultValue []
    | Field "const" word -> [ word.DeepClone() ]
    | Field "enum" words ->
        items words
        |> List.sortBy (fun word -> if List.contains (textOf word) [ "none"; "nobody"; "None"; "Nobody" ] then 0 else 1)
        |> List.map _.DeepClone()
    | Field "anyOf" cases -> items cases |> List.collect (fills hints root)
    | Field "properties" (:? JsonObject as fields) ->
        fields
        |> Seq.choose (fun pair -> Option.ofObj pair.Value |> Option.map (fun field -> pair.Key, field))
        |> Seq.toList
        |> List.fold
            (fun (rows: (string * JsonNode) list list) (name, field) ->
                let words = fills hints root field

                [ for row in rows do
                      for word in words -> row @ [ name, word ] ]
                |> List.truncate 400)
            [ [] ]
        |> List.map (fun row ->
            let filled = JsonObject()
            row |> List.iter (fun (name, word) -> filled[name] <- word.DeepClone())
            filled :> JsonNode)
    | Field "items" one ->
        let each = fills hints root one |> List.truncate 60

        (if each.Length > 8 then
             []
         else
             List.allPairs each each
             |> List.filter (fun (one, other) -> one <> other)
             |> List.map (fun (one, other) -> [ one; other ]))
        |> List.append (if each.Length > 2 then [ each ] else [])
        |> List.append ([] :: List.map List.singleton each)
        |> List.map (fun words ->
            JsonArray(words |> List.map (fun word -> orNull (word.DeepClone())) |> List.toArray) :> JsonNode)
    | Field "type" kind ->
        match textOf kind with
        | "string" -> "" :: hints |> List.map value
        | "integer"
        | "number" -> [ JsonValue.Create 1 ]
        | "boolean" -> [ JsonValue.Create false; JsonValue.Create true ]
        | _ -> []
    | _ -> []

/// Words of the player's that a page tells again, in what it refused.
let private hintsOf (page: Page) =
    [ for found in Regex.Matches(Json.serialize page.Actions, """has no ([^".]+)""") -> found.Groups[1].Value ]
    |> List.distinct

/// The answers one field away from this one, then two, then the first of all.
let private near (hints: string list) (schema: JsonNode) (answer: string) =
    let all = fills hints schema schema |> List.map _.ToJsonString() |> List.distinct

    match JsonNode.Parse answer, schema with
    | :? JsonObject as now, Field "properties" (:? JsonObject as fields) ->
        let changes =
            [ for pair in fields do
                  match pair.Value with
                  | null -> ()
                  | field -> for word in fills hints schema field -> pair.Key, word ]

        let changed (some: (string * JsonNode) list) =
            let next = now.DeepClone() :?> JsonObject
            some |> List.iter (fun (name, word) -> next[name] <- word.DeepClone())
            next.ToJsonString()

        [ yield! changes |> List.map (fun change -> changed [ change ])
          for index, (name, word) in List.indexed changes do
              for other, word' in List.skip (index + 1) changes do
                  if other <> name then
                      changed [ name, word; other, word' ] ]
        @ all
        |> List.distinct
    | _ -> all

/// The answer that stands in where nobody knows it: whom an act was against is on the page; else the emptiest.
let private neutral (schema: JsonNode option) =
    schema
    |> Option.bind (fun schema ->
        fills [] schema schema
        |> List.sortBy (fun fill -> -Regex.Count(fill.ToJsonString(), "(?i)\"(none|nobody|nothing)\""))
        |> List.tryHead)
    |> Option.map _.ToJsonString()
    |> Option.defaultValue "{}"

/// Who does what: no intent (a flight's is not kept) and not the odds that a reason tells.
let private deed (action: PlannedAction) = Regex.Replace(Json.serialize (action.Actor, action.Kind), @"p \d\.\d+", "p")

// ---------- One page again ----------

/// A page as this build makes it, with every call that it made; or why there is none.
type Again =
    { Made: Result<Page, string>
      Asked: (Call * string * JsonNode option) list }

/// `known`: the answer to a call; None is one that nobody knows, and is `unsure`.
let private playPage
    (wrapped: HttpMessageHandler -> HttpMessageHandler)
    header
    (pages: Page list)
    (page: Page)
    (known: Call -> int -> string option)
    =
    task {
        let before = Evolve.ofPages pages
        let calls = ConcurrentQueue<Call * string>()
        let schemas = ConcurrentDictionary<string, JsonNode>()

        let answer (call: Call) (text: string) (schema: JsonNode option) =
            schema |> Option.iter (fun schema -> schemas[call.Body] <- schema)
            let sent = calls |> Seq.filter (fun (earlier, _) -> earlier.Form = call.Form) |> Seq.length

            match call.Form, known call sent with
            | Prose, _ -> page.Narration
            | Word, Some answer when answer.StartsWith "=" ->
                lettered text
                |> List.tryFind (fun (_, words) -> "=" + words = answer)
                |> Option.map (fst >> sure)
                |> Option.defaultValue unsure
            | _, Some answer -> answer
            | Word, None -> unsure
            | Shape name, None ->
                // The second order of a question may have other words: it gets the first's answer.
                let first =
                    calls
                    |> Seq.tryLast
                    |> Option.filter (fun (last, _) -> last.Form = call.Form)
                    |> Option.filter (fun (last, _) ->
                        match schemas.TryGetValue last.Body, schema with
                        | (true, one), Some other -> one.ToJsonString() = other.ToJsonString()
                        | _ -> false)
                    |> Option.map (fun (last, _) -> last.Answer)

                written before page sent name schema
                |> Option.orElse first
                |> Option.defaultWith (fun () -> neutral schema)

        use http = new HttpClient(wrapped (new StandIn(answer, calls)))

        let! made =
            task {
                try
                    let! made =
                        Pipeline.turn
                            (Shared.create http Llm.defaults)
                            header
                            pages
                            page.Input
                            ignore
                            CancellationToken.None

                    return made
                with error ->
                    return Error error.Message
            }

        return
            { Made = made
              Asked =
                [ for call, text in calls ->
                      call,
                      text,
                      (match schemas.TryGetValue call.Body with
                       | true, schema -> Some schema
                       | _ -> None) ] }
    }

/// Clocks, and counters of the words alone: they say nothing of the log.
let private clocks =
    Regex
        @"^(total|setting|resampled|retried|salvaged|cast|targets|resolve|repair|interpret|narrate.*|.*check|turn.*|reply.*|replied)$"

/// Counters of what code did with the Resolver's own answer, which an older run's page does not keep (it has the operations
/// as code left them). No answer to a question brings these back.
let private settled =
    Regex
        @"^(.*dropped|.*fixed|coin.*|tiebreak.*|care.*|leave.*|quest.*|goods.*|gear.*|heal.*|owner.*|slip.*|handed.*|reward.*|spent.*|shop.*|promise.*|ransom.*)$"

/// The counters off that some answer may still bring back.
let isOpen (counter: string) =
    not (clocks.IsMatch counter || settled.IsMatch counter)
    && not (List.contains counter [ "acts"; "dice"; "log"; "repair" ])
    && not (counter.StartsWith "no page")

/// A page played by the stand-in as a run plays it with the model: with what the run would keep.
let recorded header (pages: Page list) (page: Page) =
    task {
        let recorders = ConcurrentQueue<Recorder>()

        let wrapped inner =
            let recorder = new Recorder(inner)
            recorders.Enqueue recorder
            recorder :> HttpMessageHandler

        let! played = playPage wrapped header pages page (fun _ _ -> None)
        return played.Made, recorders |> Seq.toList |> List.collect _.Take()
    }

/// How far a page is from the saved one, and in what: what was played, then the dice, the log, the counters.
let private distance (saved: Page) (again: Again) =
    match again.Made with
    | Error _ when saved.Beat.StartsWith "(no page" -> 0, []
    | Error error -> 100000, [ "no page: " + error.Split('\n')[0] ]
    | Ok page ->
        let missing (left: 'T list) (right: 'T list) =
            left
            |> List.fold
                (fun (right, lost) one ->
                    match List.tryFindIndex ((=) one) right with
                    | Some index -> List.removeAt index right, lost
                    | None -> right, lost + 1)
                (right, 0)
            |> fun (extra, lost) -> extra.Length + lost

        let counted name value = value <> 0.0 && value = Math.Floor value

        let counters =
            saved.Timings
            |> Map.filter (fun name value ->
                not (clocks.IsMatch name)
                && let now = page.Timings.TryFind name |> Option.defaultValue 0.0 in
                   if counted name value || counted name now then value <> now else (value > 0.0) <> (now > 0.0))
            |> Map.keys
            |> Seq.toList

        let acts (page: Page) = page.Actions |> List.map deed

        [ 1000 * missing (acts saved) (acts page), "acts"
          100 * missing saved.Rolls page.Rolls, "dice"
          20 * missing saved.Events page.Events + (if page.Events = saved.Events then 0 else 5), "log"
          (if page.Repaired = saved.Repaired then 0 else 10), "repair"
          yield! counters |> List.map (fun name -> 1, name) ]
        |> List.filter (fun (cost, _) -> cost > 0)
        |> fun off -> List.sumBy fst off, List.map snd off

/// The answers worth trying for a call: each word of its own that a question can have, or each way to fill its schema.
let private candidates (page: Page) (call: Call, text: string, schema: JsonNode option) =
    match call.Form with
    | Prose -> []
    | Word ->
        match lettered text with
        | [] ->
            AnswerWords.firstTokens.Keys
            |> Seq.filter (fun word -> Regex.IsMatch(text, $@"\b{word}\b"))
            |> Seq.map sure
            |> Seq.toList
        | letters -> letters |> List.map (fun (_, words) -> "=" + words) |> List.distinct
    | Shape("Interpretation" | "RoundOrders" | "Resolution") -> []
    | Shape _ ->
        schema
        |> Option.map (fun schema -> near (hintsOf page) schema call.Answer |> List.truncate 800)
        |> Option.defaultValue []

/// The questions of a page, each once, in the order asked.
/// Those after the narration are about the picture and change nothing in the log.
let private questions (again: Again) =
    again.Asked
    |> List.takeWhile (fun (call, _, _) -> not call.Form.IsProse)
    |> List.distinctBy (fun (call, _, _) -> call.Question)

/// Steps, each to a state that comes nearer, until none does. Two answers at once are tried while the log, or a counter that
/// an answer may bring back, is off.
let rec private climb page nearer further (left: int) (answers: Map<string, string>) (again: Again) =
    task {
        let best, off = distance page again

        if best = 0 || left = 0 then
            return again
        else
            let! found = nearer answers again best

            let! found =
                match found with
                | None when best >= 10 || List.exists isOpen off -> further answers again best
                | found -> Task.FromResult found

            match found with
            | Some(changed, better, _) -> return! climb page nearer further (left - 1) changed better
            | None -> return again
    }

/// Answers that bring the saved page's log back: from no sure answer, one question at a time, keeping what comes nearer.
let private search header pages (page: Page) =
    let play (answers: Map<string, string>) =
        playPage id header pages page (fun call _ -> answers.TryFind call.Question)

    /// Each change of one answer, played.
    let changes (answers: Map<string, string>) (again: Again) =
        TaskSeq.ofList
            [ for question in questions again do
                  let call, _, _ = question

                  for candidate in candidates page question do
                      if answers.TryFind call.Question <> Some candidate then
                          answers.Add(call.Question, candidate) ]
        |> TaskSeq.chunkBySize 8
        |> TaskSeq.collectSeqAsync (fun some ->
            task {
                let! played =
                    some
                    |> Array.map (fun changed ->
                        Task.Run<Map<string, string> * Again * int>(fun () ->
                            task {
                                let! again = play changed
                                return changed, again, fst (distance page again)
                            }))
                    |> Task.WhenAll

                return played
            })

    let nearer answers again best = changes answers again |> TaskSeq.tryFind (fun (_, _, cost) -> cost < best)

    /// Two answers at once: a change that comes no nearer but brings a new question, then a second.
    let further answers again best =
        let known = questions again |> List.map (fun (call, _, _) -> call.Question) |> set

        changes answers again
        |> TaskSeq.filter (fun (_, other, cost) ->
            cost < best + 100
            && questions other |> List.exists (fun (call, _, _) -> not (known.Contains call.Question)))
        |> TaskSeq.truncate 6
        |> TaskSeq.chooseAsync (fun (changed, other, _) -> nearer changed other best)
        |> TaskSeq.tryHead

    task {
        let! first = play Map.empty
        return! climb page nearer further 30 Map.empty first
    }

/// Each page of a saved line with the pages before it.
let private pagesOf (outcome: MechanicsSheet.Outcome) =
    let scene = MechanicsScenes2.scene outcome.Scene
    let story = scene.Page :: outcome.Pages

    [ for index in 1 .. outcome.Pages.Length ->
          ExploitFixtures.header scene outcome.Id outcome.Repeat, List.truncate index story, story[index] ]

/// The answers behind a saved line's pages, found by the build that played it.
let find (outcome: MechanicsSheet.Outcome) =
    TaskSeq.ofList (pagesOf outcome)
    |> TaskSeq.mapAsync (fun (header, before, page) ->
        task {
            let! again = search header before page
            let _, off = distance page again

            return
                { Id = outcome.Id
                  Repeat = outcome.Repeat
                  Page = page.Number
                  Input = page.Input
                  Calls = again.Asked |> List.map (fun (call, _, _) -> call)
                  Fits =
                    not (
                        off
                        |> List.exists (fun part ->
                            part = "acts"
                            || part = "dice"
                            || part = "log"
                            || part = "repair"
                            || part.StartsWith "no page")
                    )
                  Off = off
                  Scene = sceneHash before.Head }
        })
    |> TaskSeq.toListAsync

/// The calls that a run kept for one line, page by page: a page ends with its narration. Where the count is another (a page
/// that code tells has none), each page has them all.
let kept (outcome: MechanicsSheet.Outcome) (calls: Call list) =
    let parts =
        calls
        |> List.fold
            (fun parts call ->
                match parts, call.Form with
                | (last: Call list) :: earlier, Shape("Interpretation" | "RoundOrders") when
                    last |> List.exists _.Form.IsProse
                    ->
                    [ call ] :: last :: earlier
                | last :: earlier, _ -> (last @ [ call ]) :: earlier
                | [], _ -> [ [ call ] ])
            []
        |> List.rev

    let scene = MechanicsScenes2.scene outcome.Scene

    outcome.Pages
    |> List.mapi (fun index page ->
        { Id = outcome.Id
          Repeat = outcome.Repeat
          Page = page.Number
          Input = page.Input
          Calls = if parts.Length = outcome.Pages.Length then parts[index] else calls
          Fits = true
          Off = []
          Scene = sceneHash scene.Page })

/// A page of a saved run by this build.
type Replayed =
    {
        Saved: Page
        Now: Result<Page, string>
        /// Asked now and never then: `unsure` stood in.
        New: Call list
        /// Asked then in other words.
        Reworded: Call list
        /// An answer to a question that gives the saved log, where the stand-in's own does not: the page hangs on it.
        HangsOn: (Call * string) list
        SceneChanged: bool
        /// The Resolver was asked once more than then.
        AsksRepair: bool
        /// Counters of the build that played it which its found answers do not bring back.
        Missing: string list
    }

let private great = set [ "Interpretation"; "RoundOrders"; "Resolution" ]

/// One saved page by this build, with the answers of the build that played it.
let again (saved: PageCalls) header (before: Page list) (page: Page) =
    let play (answers: Map<string, string>) =
        playPage id header before page (fun call sent ->
            let same (test: Call -> bool) =
                let found = saved.Calls |> List.filter (fun one -> one.Form = call.Form && test one)
                found |> List.tryItem (min sent (found.Length - 1)) |> Option.map _.Answer

            answers.TryFind call.Question
            |> Option.orElseWith (fun () -> same (fun one -> one.Body = call.Body))
            |> Option.orElseWith (fun () -> same (fun one -> one.Question = call.Question))
            |> Option.orElseWith (fun () ->
                match call.Form with
                | Shape name when great.Contains name -> same (fun _ -> true)
                | _ -> None))

    task {
        let! now = play Map.empty
        let isKnown (call: Call) = saved.Calls |> List.exists (fun one -> one.Question = call.Question)

        let isGreat (call: Call) =
            match call.Form with
            | Prose -> true
            | Shape name -> great.Contains name
            | Word -> false

        let fresh = questions now |> List.filter (fun (call, _, _) -> not (isKnown call || isGreat call))

        // The same acts, dice and log; what the counters say is not asked.
        let isAsThen (again: Again) =
            match again.Made with
            | Ok made ->
                made.Events = page.Events
                && made.Rolls = page.Rolls
                && List.map deed made.Actions = List.map deed page.Actions
            | Error _ -> false

        let logOf (again: Again) = again.Made |> Result.map _.Events |> Result.toOption

        // Which one answer brings the log of then back?
        let! hangs =
            if logOf now = Some page.Events then
                Task.FromResult []
            else
                TaskSeq.ofList
                    [ for question in questions now do
                          let call, _, _ = question

                          for candidate in candidates page question -> call, candidate ]
                |> TaskSeq.mapAsync (fun (call, candidate) ->
                    task {
                        let! other = play (Map [ call.Question, candidate ])
                        return call, candidate, isAsThen other
                    })
                |> TaskSeq.filter (fun (_, _, fits) -> fits)
                |> TaskSeq.map (fun (call, candidate, _) -> call, candidate)
                |> TaskSeq.toListAsync

        let asked shape (calls: Call list) = calls |> List.filter (fun call -> call.Form = Shape shape) |> List.length

        let calls = now.Asked |> List.map (fun (call, _, _) -> call)

        return
            { Saved = page
              Now = now.Made
              New = fresh |> List.map (fun (call, _, _) -> call)
              Reworded =
                calls
                |> List.filter (fun call -> isGreat call && call.Form <> Prose)
                |> List.filter (fun call -> saved.Calls |> List.forall (fun one -> one.Body <> call.Body))
              HangsOn = hangs
              SceneChanged = sceneHash before.Head <> saved.Scene
              Missing = saved.Off |> List.filter (clocks.IsMatch >> not)
              AsksRepair = asked "Resolution" calls > asked "Resolution" saved.Calls }
    }

let private isOf (outcome: MechanicsSheet.Outcome) (page: Page) (calls: PageCalls) =
    calls.Id = outcome.Id
    && calls.Repeat = outcome.Repeat
    && calls.Page = page.Number
    && calls.Input = page.Input

/// A saved line's pages by this build.
let replay (saved: PageCalls list) (outcome: MechanicsSheet.Outcome) =
    TaskSeq.ofList (pagesOf outcome)
    |> TaskSeq.mapAsync (fun (header, before, page) ->
        match saved |> List.tryFind (fun one -> isOf outcome page one) with
        | Some calls when calls.Fits ->
            task {
                let! made = again calls header before page
                return Some made
            }
        | _ -> Task.FromResult None)
    |> TaskSeq.toListAsync
