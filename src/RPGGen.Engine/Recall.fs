/// Retrieval (#31, docs/design/retrieval.md): the few older records closest to the player's action, brought back for
/// the Resolver. Code decides what may be recalled (`candidates`: only what the slice has lost), how much (`pick`) and
/// who reads it (the Resolver alone); the embedder only ranks. The memories are derived from the page log every time
/// (`batch`), from an allowlist of sources: a page's summary and beat, a chronicle entry's account of its pages, and
/// the facts and lore a page set. The DM's notebook and the narration are never read. Vectors are a memo of text to
/// vector (`Shelf`), so tear-out, fork and a change of embedder need no code of their own.
module RPGGen.Engine.Recall

open System
open System.ClientModel
open System.ClientModel.Primitives
open System.Collections.Concurrent
open System.Diagnostics
open System.Net.Http
open System.Security.Cryptography
open System.Text
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open FsToolkit.ErrorHandling
open Microsoft.Extensions.AI
open global.OpenAI
open RPGGen.Core

/// The embedder installed in LM Studio (PLAN: nomic), served at /v1/embeddings. 768 numbers a vector.
let model = "text-embedding-nomic-embed-text-v1.5"

/// The task prefixes nomic-embed-text asks for (its model card): one for what is stored, one for what is asked.
let documentPrefix = "search_document: "
let queryPrefix = "search_query: "

type Vector = float32 array

type Source =
    /// A page's own record: the Resolver's summary and beat.
    | OfPage
    /// A chronicle entry's account of the pages `from` to the page it is on (#29).
    | OfEntry of from: int
    /// A fact the page set (its asides' included).
    | OfFact of key: string * value: string
    /// A lore line the page added (its asides' included).
    | OfLore

/// One thing that may be recalled: where it came from, the page it is on, the text embedded and the text shown.
type Memory =
    { Source: Source
      Page: int
      Text: string
      Shown: string }

/// A page's memories, in a fixed order (its record, its chronicle entry, then its facts and lore in event order): a
/// pure function of the page, so the page's embedding request is the same every time.
let batch (page: Page) : Memory list =
    let record = [ page.Summary; page.Beat ] |> List.map _.Trim() |> List.filter (fun part -> part <> "")

    // The allowlist: the page's own events and its asides', never its notebook (Evolve.pageEvents adds that).
    let events = page.Events @ (page.Asides |> Option.defaultValue [] |> List.collect _.Events)

    [ match record with
      | [] -> ()
      | parts ->
          { Source = OfPage
            Page = page.Number
            Text = String.concat "\n" parts
            Shown = List.last parts }
      match page.Chronicle with
      | Some entry when entry.ThesePages.Trim() <> "" ->
          { Source = OfEntry entry.From
            Page = page.Number
            Text = entry.ThesePages.Trim()
            Shown = entry.ThesePages.Trim() }
      | _ -> ()
      for event in events do
          match event with
          | FactSet(key, value) ->
              { Source = OfFact(key, value)
                Page = page.Number
                Text = $"{key} = {value}"
                Shown = $"{key} = {value}" }
          | LoreAdded text when text.Trim() <> "" ->
              { Source = OfLore
                Page = page.Number
                Text = text.Trim()
                Shown = text.Trim() }
          | _ -> () ]
    |> List.distinctBy _.Text

/// What may be recalled for the page written after `pages`: only what `slice` (the Resolver's state slice over
/// `world` and `pages`) no longer shows. A page whose summary line has left the slice (at or before the latest
/// chronicle entry); every chronicle entry's account of its own pages; a fact or lore line the world still holds
/// that the slice does not print (today it prints them all, so none). A text recorded twice keeps its latest page.
/// None before the first chronicle entry.
let candidates (slice: string) (world: World) (pages: Page list) : Memory list =
    let chronicled = Prompts.latestChronicle pages |> Option.map (fun (page, _) -> page.Number)

    pages
    |> List.collect batch
    |> List.filter (fun memory ->
        match memory.Source with
        | OfPage -> chronicled |> Option.exists (fun last -> memory.Page <= last)
        | OfEntry _ -> true
        | OfFact(key, value) -> world.Facts.TryFind key = Some value && not (slice.Contains $"- {key} = {value}")
        | OfLore -> List.contains memory.Text world.Lore && not (slice.Contains $"- {memory.Text}"))
    |> List.rev
    |> List.distinctBy _.Text
    |> List.rev

/// The text sent to the embedder for a memory.
let document (memory: Memory) = documentPrefix + memory.Text

/// What a turn asks with: the player's words and each action's intent, one a line.
let question (input: string) (actions: PlannedAction list) =
    input :: (actions |> List.map _.Intent)
    |> List.map _.Trim()
    |> List.filter (fun line -> line <> "")
    |> List.distinct
    |> String.concat "\n"

/// A text's key in the memo: 32 hex digits of the SHA-256 of the embedder's name and the text as sent.
let key (embedderModel: string) (text: string) =
    SHA256.HashData(Encoding.UTF8.GetBytes(embedderModel + "\n" + text))
    |> Convert.ToHexString
    |> _.Substring(0, 32).ToLowerInvariant()

/// A vector as the memo stores it: base64 of its float32 values.
let encode (vector: Vector) = vector |> Array.collect BitConverter.GetBytes |> Convert.ToBase64String

/// A stored vector, or None when the text is not one.
let decode (text: string) : Vector option =
    try
        match Convert.FromBase64String text with
        | bytes when bytes.Length > 0 && bytes.Length % 4 = 0 ->
            Some(Array.init (bytes.Length / 4) (fun index -> BitConverter.ToSingle(bytes, index * 4)))
        | _ -> None
    with :? FormatException ->
        None

/// Cosine similarity; 0 for vectors of different lengths or with no length.
let cosine (one: Vector) (other: Vector) =
    if one.Length <> other.Length || one.Length = 0 then
        0.0
    else
        let dot = Array.fold2 (fun sum left right -> sum + float left * float right) 0.0 one other
        let size (vector: Vector) = sqrt (vector |> Array.sumBy (fun value -> float value * float value))

        match size one * size other with
        | 0.0 -> 0.0
        | sizes -> dot / sizes

/// How much is recalled (docs/design/retrieval.md section 6).
type Settings =
    {
        /// The lowest similarity that counts. Unmeasured until the GPU run picks it (`RPGGen.Eval recall --floors`).
        Floor: float
        /// At most this many items in all, and this many chronicle entries among them.
        Items: int
        Entries: int
        /// The longest item, and the longest section, in characters (about 4 to a token).
        ItemCharacters: int
        Characters: int
    }

let defaults =
    { Floor = 0.5
      Items = 4
      Entries = 1
      ItemCharacters = 420
      Characters = 1400 }

type Scored = { Memory: Memory; Score: float }

/// The memories that have a vector, the closest to `query` first; ties go to the newer page, then by text, so the
/// order never depends on a hash.
let rank (query: Vector) (vectorOf: Memory -> Vector option) (memories: Memory list) : Scored list =
    memories
    |> List.choose (fun memory ->
        vectorOf memory
        |> Option.map (fun vector ->
            { Memory = memory
              Score = cosine query vector }))
    |> List.sortBy (fun scored -> -scored.Score, -scored.Memory.Page, scored.Memory.Text)

/// `text` on one line, spaces collapsed, cut to `limit` characters at the last sentence's end inside it (or at a word,
/// with an ellipsis, when no sentence ends in its second half).
let private cut (limit: int) (text: string) =
    let single =
        String.Join(" ", text.Split([| ' '; '\t'; '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries))

    if single.Length <= limit then
        single
    else
        let head = single.Substring(0, limit)

        match head.LastIndexOfAny [| '.'; '!'; '?' |] with
        | stop when stop > limit / 2 -> head.Substring(0, stop + 1)
        | _ ->
            match head.LastIndexOf ' ' with
            | space when space > 0 -> head.Substring(0, space).TrimEnd(',', ';', ':') + "…"
            | _ -> single.Substring(0, limit - 1) + "…"

/// A memory as the Resolver reads it: what it is, then its text, cut to the item limit.
let line (settings: Settings) (memory: Memory) =
    let label =
        match memory.Source with
        | OfPage -> $"Page {memory.Page}"
        | OfEntry from -> $"Pages {from} to {memory.Page}"
        | OfFact _ -> "Fact"
        | OfLore -> "Lore"

    $"- {label}: {cut settings.ItemCharacters memory.Shown}"

/// A source's place among memories of one page: the page, its chronicle entry, then facts and lore.
let private rankOfSource (source: Source) =
    match source with
    | OfPage -> 0
    | OfEntry _ -> 1
    | OfFact _ -> 2
    | OfLore -> 3

/// The section's heading. It states what the lines are, and tells the model nothing to do (holly-lessons:
/// instructions placed in data get read out).
let heading = "EARLIER IN THE STORY (older pages closest to this action):"

/// The ranked memories that are recalled: at or above the floor, the closest first, while the limits on items,
/// chronicle entries and characters hold (one that does not fit is passed over, and a shorter one after it may still
/// fit). The characters are the whole section's (`section`): the blank line, the heading and each line with its line
/// end. Returned in page order.
let pick (settings: Settings) (ranked: Scored list) : Scored list =
    ranked
    |> List.filter (fun scored -> scored.Score >= settings.Floor)
    |> List.fold
        (fun (kept: Scored list, entries: int, characters: int) scored ->
            let isEntry = scored.Memory.Source.IsOfEntry
            let length = (line settings scored.Memory).Length + Environment.NewLine.Length

            if
                kept.Length >= settings.Items
                || (isEntry && entries >= settings.Entries)
                || characters + length > settings.Characters
            then
                kept, entries, characters
            else
                scored :: kept, entries + (if isEntry then 1 else 0), characters + length)
        ([], 0, 2 * Environment.NewLine.Length + heading.Length)
    |> fun (kept, _, _) ->
        kept
        |> List.sortBy (fun scored -> scored.Memory.Page, rankOfSource scored.Memory.Source, scored.Memory.Text)

/// The section's lines: a blank line, the heading and one line per picked memory; none when nothing is picked.
let lines (settings: Settings) (picked: Scored list) : string list =
    if picked.IsEmpty then
        []
    else
        [ ""; heading; yield! picked |> List.map (fun scored -> line settings scored.Memory) ]

/// The section as it follows the Resolver's state slice, each line ended as the slice's lines are; "" when nothing is
/// picked, so the request is then byte-identical.
let section (settings: Settings) (picked: Scored list) =
    lines settings picked |> List.map (fun text -> text + Environment.NewLine) |> String.concat ""

// ---------- The embedder ----------

type Embedder = IEmbeddingGenerator<string, Embedding<float32>>

/// The embedder in LM Studio through the OpenAI client, over `http` (the engine's client, so a cassette records and
/// replays its requests like any other).
let embedder (http: HttpClient) (settings: Llm.Settings) (embedderModel: string) : Embedder =
    OpenAIClient(
        ApiKeyCredential "lm-studio",
        OpenAIClientOptions(Endpoint = Uri settings.Endpoint, Transport = new HttpClientPipelineTransport(http))
    )
        .GetEmbeddingClient(embedderModel)
        .AsIEmbeddingGenerator()

/// An embedder that asks no model: `vectorOf` makes each text's vector. For tests and offline baselines.
let embedderOf (vectorOf: string -> Vector) : Embedder =
    { new Embedder with
        member _.GenerateAsync(values, _, _) =
            GeneratedEmbeddings(values |> Seq.map (fun text -> Embedding<float32>(ReadOnlyMemory(vectorOf text))))
            |> Task.FromResult

        member _.GetService(_, _) = null
        member _.Dispose() = () }

/// The slots of the word-hash vector.
let private lexicalSize = 256

/// FNV-1a over a word's characters: the same slot in every process (String.GetHashCode is not).
let private slot (word: string) =
    word
    |> Seq.fold (fun hash letter -> (hash ^^^ uint32 letter) * 16777619u) 2166136261u
    |> fun hash -> int (hash % uint32 lexicalSize)

/// Words too common to tell one page from another.
let private common =
    set
        [ "the"
          "and"
          "was"
          "were"
          "with"
          "that"
          "this"
          "from"
          "into"
          "they"
          "them"
          "their"
          "then"
          "there"
          "her"
          "his"
          "him"
          "she"
          "its"
          "for"
          "who"
          "had"
          "has"
          "have"
          "are"
          "but"
          "not"
          "out"
          "all"
          "you"
          "your"
          "our"
          "been"
          "what"
          "which"
          "when"
          "where"
          "while"
          "party" ]

/// A text as a bag of its words (three letters or more, lower case, the common ones and the task prefix left out),
/// hashed into `lexicalSize` slots and scaled to length 1. Texts that share words are close; meaning counts for nothing.
let lexicalVector (text: string) : Vector =
    let body =
        [ documentPrefix; queryPrefix ]
        |> List.tryFind (fun (prefix: string) -> text.StartsWith prefix)
        |> Option.map (fun prefix -> text.Substring prefix.Length)
        |> Option.defaultValue text

    let counts =
        body.ToLowerInvariant().Split([| ' '; '\t'; '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries)
        |> Array.map (String.filter Char.IsLetterOrDigit)
        |> Array.filter (fun word -> word.Length >= 3 && not (common.Contains word))
        |> Array.countBy slot
        |> Map.ofArray

    let size = sqrt (counts |> Map.toSeq |> Seq.sumBy (fun (_, count) -> float (count * count)))

    Array.init lexicalSize (fun index ->
        match counts.TryFind index with
        | Some count when size > 0.0 -> float32 (float count / size)
        | _ -> 0.0f)

/// The word-hash embedder: no model, the same vectors every time. Tests, the fake arm and the offline baseline
/// (`RPGGen.Eval recall --lexical`); never a measure of what nomic recalls.
let lexical: Embedder = embedderOf lexicalVector

/// How long one embedding step may take in all before the turn goes on without it.
let deadline = TimeSpan.FromSeconds 20.0

/// The vectors of `texts`, in order, in one request. Error says why there are none; the caller's own cancellation is
/// raised, never returned.
let embed (generator: Embedder) (texts: string list) (ct: CancellationToken) : Task<Result<Vector list, string>> =
    task {
        try
            let! generated = generator.GenerateAsync(texts, cancellationToken = ct)
            let vectors = [ for one in generated -> one.Vector.ToArray() ]

            return
                if vectors.Length <> texts.Length then
                    Error $"the embedder gave {vectors.Length} vectors for {texts.Length} texts"
                elif vectors |> List.exists Array.isEmpty then
                    Error "the embedder gave an empty vector"
                else
                    Ok vectors
        with
        | :? OperationCanceledException as cancelled when ct.IsCancellationRequested -> return raise cancelled
        | error -> return Error $"the embedder did not answer ({error.GetBaseException().Message})"
    }

// ---------- The memo and the two steps ----------

/// Each story's memo of text to vector, by `key`. `Learn` adds to it; nothing is ever taken out (a vector nobody
/// asks for is never read).
type Shelf =
    { Known: string -> Map<string, Vector>
      Learn: string -> (string * Vector) list -> unit }

/// A shelf kept in memory (eval runs and tests). A shared concurrent sink: stories may be written at once.
let inMemory () : Shelf =
    let stories = ConcurrentDictionary<string, Map<string, Vector>>()

    let add (known: Map<string, Vector>) (learned: (string * Vector) list) =
        learned |> List.fold (fun memo (textKey, vector) -> Map.add textKey vector memo) known

    { Known =
        fun story ->
            match stories.TryGetValue story with
            | true, known -> known
            | _ -> Map.empty
      Learn =
        fun story learned ->
            stories.AddOrUpdate(story, (fun _ -> add Map.empty learned), (fun _ known -> add known learned))
            |> ignore }

type Recaller =
    {
        Embedder: Embedder
        /// The embedder's name: part of every memo key, so another embedder never reads this one's vectors.
        Model: string
        Shelf: Shelf
        Settings: Settings
    }

/// Embed every memory of `pages` that has no vector yet, or (given `dimensions`) only a vector of another length (one
/// left by another embedder under the same name): page by page in page order, each page's memories in one request in
/// their fixed order (`batch`). Ok: how many vectors were learned, each key once. Error at the first failure; what was
/// learned before it is kept.
let private rememberSized
    (dimensions: int option)
    (recaller: Recaller)
    (story: string)
    (pages: Page list)
    (ct: CancellationToken)
    : Task<Result<int, string>> =
    task {
        try
            let known = recaller.Shelf.Known story
            let memoKey (memory: Memory) = key recaller.Model (document memory)

            let isKnown (textKey: string) =
                match known.TryFind textKey, dimensions with
                | None, _ -> false
                | Some _, None -> true
                | Some vector, Some size -> vector.Length = size

            let due =
                pages |> List.map batch |> List.filter (List.exists (fun memory -> not (isKnown (memoKey memory))))

            let! learned =
                TaskSeq.ofList due
                |> TaskSeq.foldAsync
                    (fun (learned: Result<Set<string>, string>) memories ->
                        task {
                            match learned with
                            | Error _ -> return learned
                            | Ok keys ->
                                match! embed recaller.Embedder (memories |> List.map document) ct with
                                | Error error -> return Error error
                                | Ok vectors ->
                                    let fresh =
                                        List.zip (memories |> List.map memoKey) vectors
                                        |> List.distinctBy fst
                                        |> List.filter (fun (textKey, _) ->
                                            not (isKnown textKey) && not (keys.Contains textKey))

                                    recaller.Shelf.Learn story fresh

                                    return
                                        Ok(fresh |> List.fold (fun known (textKey, _) -> Set.add textKey known) keys)
                        })
                    (Ok Set.empty)

            return learned |> Result.map _.Count
        with
        | :? OperationCanceledException as cancelled when ct.IsCancellationRequested -> return raise cancelled
        | error -> return Error error.Message
    }

/// Embed every memory of `pages` that has no vector yet (`rememberSized`, any length).
let remember (recaller: Recaller) (story: string) (pages: Page list) (ct: CancellationToken) =
    rememberSized None recaller story pages ct

/// What one question recalled.
type Outcome =
    {
        /// The section for the Resolver (`section`), "" when nothing was recalled.
        Text: string
        Picked: Scored list
        /// Every candidate that has a vector, the closest first (what `pick` chose from).
        Ranked: Scored list
        /// How many memories could have been recalled, and how many of them scored under the floor.
        Candidates: int
        BelowFloor: int
        Seconds: float
        /// Why nothing could be recalled (the embedder failed or ran out of time); None when the step ran.
        Problem: string option
    }

/// The closest memories to `query` for the page written after `pages`, whose Resolver reads `slice` over `world`.
/// With no candidate or no query nothing is sent. Otherwise any memory without a vector is embedded first
/// (`remember`), then the query alone in one request. It never fails: a problem leaves the section empty and is
/// named in the outcome. Only the caller's own cancellation is raised.
let recall
    (recaller: Recaller)
    (story: string)
    (slice: string)
    (world: World)
    (pages: Page list)
    (query: string)
    (ct: CancellationToken)
    : Task<Outcome> =
    task {
        let stopwatch = Stopwatch.StartNew()
        let memories = candidates slice world pages

        let outcome (ranked: Scored list) (problem: string option) =
            let picked = pick recaller.Settings ranked

            { Text = section recaller.Settings picked
              Picked = picked
              Ranked = ranked
              Candidates = memories.Length
              BelowFloor = ranked |> List.filter (fun scored -> scored.Score < recaller.Settings.Floor) |> List.length
              Seconds = Math.Round(stopwatch.Elapsed.TotalSeconds, 3)
              Problem = problem }

        if memories.IsEmpty || query.Trim() = "" then
            return outcome [] None
        else
            use limit = CancellationTokenSource.CreateLinkedTokenSource ct
            limit.CancelAfter deadline

            let! ranked =
                task {
                    try
                        return!
                            taskResult {
                                let! _ = remember recaller story pages limit.Token
                                let! vectors = embed recaller.Embedder [ queryPrefix + query.Trim() ] limit.Token
                                // A vector of another length is another embedder's: embed its page again (no request
                                // when every vector has the query's length).
                                let! _ = rememberSized (Some vectors.Head.Length) recaller story pages limit.Token
                                let known = recaller.Shelf.Known story

                                return
                                    rank
                                        vectors.Head
                                        (fun memory -> known.TryFind(key recaller.Model (document memory)))
                                        memories
                            }
                    with
                    | :? OperationCanceledException when not ct.IsCancellationRequested ->
                        return Error "the embedder took too long"
                    | :? OperationCanceledException as cancelled -> return raise cancelled
                    | error -> return Error error.Message
                }

            match ranked with
            | Error problem -> return outcome [] (Some problem)
            | Ok ranked -> return outcome ranked None
    }
