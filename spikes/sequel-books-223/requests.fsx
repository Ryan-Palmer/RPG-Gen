// #223 redesign, step 1 (docs/design/sequel-books.md §9): which cause matters. The arc's first call only, on the six
// seen books, with four requests, taken in turn:
//   A  today's
//   B  without the quoted throughline and ending question
//   C  B, also without what pages wrote (facts, lore, the tale, place tags) and the heroes' old aims
//   D  the whole redesign: a request of its own, with code's picks and a new place
// Writes evals/runs/<stamp>-<label>/: drafts.jsonl (every draft with its request's letter), blind.txt (for the reader: each
// book's arc, then its new arcs in a shuffled order under numbers) and key.txt (number to letter). Gemma, play or eval mode.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/sequel-books-223/requests.fsx <label> <repeats, 0 writes the requests to .run/requests223> <story> ...
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let label, repeats, stories =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | label :: repeats :: stories when not stories.IsEmpty -> label, int repeats, stories
    | _ -> failwith "usage: requests.fsx <label> <repeats> <run folder>/<scenario>/<seed> ..."

let wanted (result: Result<'T, string>) =
    match result with
    | Ok value -> value
    | Error error -> failwith error

let books =
    [ for story in stories do
          let parts = story.Replace('\\', '/').Split '/'
          let scenario, seed = parts[parts.Length - 2], int parts[parts.Length - 1]
          let folder = String.Join("/", Array.take (parts.Length - 2) parts)

          let _, _, pages =
              Images.readSet (Path.Combine(folder, "pages.jsonl"))
              |> wanted
              |> List.find (fun (name, number, _) -> name = scenario && number = seed)

          let last = List.last pages
          let closing = Some(Option.defaultValue [] last.Arced @ [ BookClosed last.Number ])
          let closed = List.take (pages.Length - 1) pages @ [ { last with Arced = closing } ]
          let finished = Evolve.ofPages closed
          $"{scenario}-{seed}", Option.get finished.Arc, Sequel.ofBook finished.Bible.Title closed |> wanted ]

/// `text` with `part` replaced; the script stops if the app's words have changed under it.
let swap (part: string) (other: string) (text: string) =
    if text.Contains part then text.Replace(part, other) else failwith $"not in the request: {part}"

// ---------- Code's picks (D) ----------

let threats =
    [ "a theft or a smuggling scheme"
      "a debt or a bargain come due"
      "a curse or the restless dead"
      "a forbidden rite"
      "a dangerous beast"
      "a sickness"
      "a feud between two families or guilds"
      "a disappearance"
      "a disputed claim to a title, land or an inheritance"
      "raiders or an invading force"
      "a natural disaster on its way"
      "an impostor" ]

/// The first books' own kinds. In the app a choice question names them; here they are set by hand, before the run.
let firstKinds =
    Map
        [ "compass-wolves-2", [ "a forbidden rite"; "a curse or the restless dead"; "a disappearance" ]
          "greyhollow-talk-2", [ "a curse or the restless dead" ]
          "bell-canals-2", [ "a theft or a smuggling scheme"; "a forbidden rite" ]
          "greyhollow-goblins-3", [ "a curse or the restless dead" ]
          "bell-talk-3", [ "a theft or a smuggling scheme"; "a forbidden rite" ]
          "compass-chaotic-1", [ "a debt or a bargain come due"; "a theft or a smuggling scheme" ] ]

let stakes =
    [ "one person's life"
      "a place people live in"
      "a thing that many want"
      "a bond between two people"
      "someone's good name" ]

/// One old thread at most: an owed promise, else an open quest, else a living person the party knows who is no foe. A
/// person by name only: how they were first seen is a scene of the first book.
let threadOf (world: World) =
    let promised =
        world.Promises
        |> List.tryHead
        |> Option.bind (fun promise -> World.tryCharacter promise.From world |> Option.map (fun who -> who, promise))
        |> Option.map (fun (who, promise) ->
            let what =
                promise.Item
                |> Option.bind world.Items.TryFind
                |> Option.map _.Name
                |> Option.defaultValue (Legality.money promise.Cp)

            $"{who.Name}, who still owes the party {what}")

    let quest () =
        world.Quests.Values |> Seq.tryHead |> Option.map (fun quest -> $"an open quest, {quest.Title}: {quest.Goal}")

    let known () =
        world.Characters.Values
        |> Seq.tryFind (fun who ->
            who.Life = Alive
            && who.Attitude <> Hostile
            && not (List.contains who.Id world.Party)
            && not (who.Tags.Contains "hidden"))
        |> Option.map (fun who -> $"{who.Name}, whom the party has met")

    promised |> Option.orElseWith quest |> Option.orElseWith known

// ---------- The four requests ----------

let tie = " Tie at least one act to a party member's concept."

let requestA (sequel: Sequel.Sequel) =
    ArcPrompts.spineUser sequel.World [] sequel.World.Locations[sequel.World.PartyLocation]
    + ArcPrompts.sequelSpine sequel

let unquoted (sequel: Sequel.Sequel) (request: string) =
    request
    |> swap $"\n- It was about this: {sequel.Throughline}" ""
    |> swap $"\n- It settled this question: {sequel.Ending}" ""
    |> swap "its last scene is over and its danger is dealt with:" "its last scene is over and its danger is dealt with."

let requestB (sequel: Sequel.Sequel) = requestA sequel |> unquoted sequel

let requestC (sequel: Sequel.Sequel) =
    let world = sequel.World

    let bare =
        { world with
            Facts = Map.empty
            Lore = []
            Locations = world.Locations |> Map.map (fun _ place -> { place with Tags = Set.empty })
            Characters =
                world.Characters
                |> Map.map (fun id character ->
                    if List.contains id world.Party then
                        { character with
                            Concept = "one of the party" }
                    else
                        character) }

    requestA { sequel with World = bare } |> unquoted sequel |> swap tie ""

let requestD (book: int) (repeat: int) (name: string) (sequel: Sequel.Sequel) =
    let world = sequel.World
    let bible = world.Bible
    let kinds = threats |> List.except firstKinds[name]
    let threat = kinds[(book * 5 + repeat) % kinds.Length]
    let stake = stakes[(book + repeat) % stakes.Length]

    let hero (character: Character) =
        let kind = character.Class |> Option.map string |> Option.defaultValue ""
        $"- {character.Name}: {kind}. {character.Visual}"

    // The app's own words for what to write, but for where the story starts and the heroes' aims.
    let write =
        let whole = ArcPrompts.spineUser world [] world.Locations[world.PartyLocation]

        whole.Substring(whole.IndexOf "WRITE NOW:")
        |> swap tie ""
        |> swap
            $"the story starts at {world.Locations[world.PartyLocation].Name}."
            "the story starts at a new place, about a week's travel from where the party was: the first entry of your Cast, a Place with a name of its own."

    String.concat
        "\n"
        [ yield $"THE WORLD: {bible.Genre}. Tone: {bible.Tone}. Magic: {bible.Magic}. Never: {bible.Limits}."
          yield ""
          yield "THE PARTY (never in the cast):"
          yield! world.Party |> List.map (fun id -> hero world.Characters[id])
          yield ""
          yield "THIS STORY, already settled:"
          yield $"- The threat is {threat}."
          yield $"- What is at stake is {stake}."
          yield "- The first act's front belongs to someone the party has never met."
          match threadOf world with
          | Some thread -> yield $"- One person or matter from the party's past comes back in a small part: {thread}. Everyone else is new."
          | None -> yield "- Everyone in it is new."
          yield ""
          yield write ]

let requests (book: int) (repeat: int) (name: string) (sequel: Sequel.Sequel) =
    [ "A", requestA sequel
      "B", requestB sequel
      "C", requestC sequel
      "D", requestD book repeat name sequel ]

// ---------- What the reader sees ----------

let told (throughline: string) (ending: string) (situation: string) (acts: (string * string * string * string) list) =
    [ yield $"Throughline: {throughline}"
      yield $"Ending question: {ending}"
      yield $"Opening situation: {situation}"
      for question, front, wants, turn in acts do
          yield $"Act: {question} Front: {front}. Wants: {wants} Turning point: {turn}" ]

let toldArc (arc: Arc) =
    told
        arc.Throughline
        arc.Ending
        arc.Opening.Situation
        (arc.Acts
         |> List.map (fun act ->
             act.Question,
             act.Front.Name,
             act.Front.Wants,
             arc.Beats
             |> List.tryFind (fun beat -> beat.Act = act.Number && beat.Turn)
             |> Option.map _.What
             |> Option.defaultValue ""))

let toldDraft (draft: ArcDraft.Spine) =
    told
        draft.Throughline
        draft.Ending
        draft.Opening.Situation
        (draft.Acts |> List.map (fun act -> act.Question, act.Front.Name, act.Front.Wants, act.TurningPoint.What))
    @ [ for entry in draft.Cast -> $"Cast: {entry.Name}: {entry.Role}" ]

if repeats = 0 then
    let folder = ".run/requests223"
    Directory.CreateDirectory folder |> ignore

    for book, (name, _, sequel) in List.indexed books do
        for letter, request in requests book 1 name sequel do
            File.WriteAllText(Path.Combine(folder, $"{name}-{letter}.txt"), request)
            printfn "%s %s: %d characters" name letter request.Length
else
    let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
    let repoRoot = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
    let folder = Path.Combine(RunsRoot.folder repoRoot, RunsRoot.runId label)
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, "settings.json"), Json.serialize (ModelGuard.recorded mode))
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 3.0)
    let writer = ArcStep.writer (Shared.create http Llm.defaults)

    let drafts =
        [ for repeat in 1..repeats do
              for book, (name, _, sequel) in List.indexed books do
                  (ModelGuard.ensure (ModelGuard.live mode) $"before {name} {repeat}").GetAwaiter().GetResult()

                  for letter, request in requests book repeat name sequel do
                      let clock = Diagnostics.Stopwatch.StartNew()
                      let draft = (writer.Spine request CancellationToken.None).GetAwaiter().GetResult()

                      let line =
                          {| Book = name
                             Repeat = repeat
                             Request = letter
                             Seconds = clock.Elapsed.TotalSeconds
                             Draft = Result.toOption draft
                             Error = (match draft with Error error -> Some error | Ok _ -> None) |}

                      File.AppendAllLines(Path.Combine(folder, "drafts.jsonl"), [ Json.serialize line ])
                      name, repeat, letter, draft

                  printfn "%s %d done %s" name repeat (DateTime.Now.ToString "HH:mm:ss") ]

    let shuffle = Random 223
    let write (file: string) (lines: string list) = File.AppendAllLines(Path.Combine(folder, file), lines)

    for book, (name, first, _) in List.indexed books do
        write "blind.txt" [ $"######## BOOK {book + 1}: THE FIRST BOOK"; yield! toldArc first; "" ]

        drafts
        |> List.filter (fun (book, _, _, _) -> book = name)
        |> List.sortBy (fun _ -> shuffle.Next())
        |> List.iteri (fun index (_, repeat, letter, draft) ->
            let number = $"{book + 1}.{index + 1}"
            write "key.txt" [ $"{number} {letter} {name} {repeat}" ]

            write
                "blind.txt"
                [ yield $"---- {number}"
                  match draft with
                  | Ok draft -> yield! toldDraft draft
                  | Error _ -> yield "NO ARC"
                  yield "" ])

    printfn "written: %s" folder
