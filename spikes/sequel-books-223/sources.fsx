// #223 redesign, offline (no model): what the second live run's 12 arcs share with their first books, and where in the
// requests it stood. The requests are the app's own, caught before they are sent.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/sequel-books-223/sources.fsx <openings run folder> <out folder> <story as given to openings.fsx> ...
// Writes <out>/<book>-spine.txt and -page.txt (the requests); prints the word overlaps and the control.
#load "../refs.fsx"

open System
open System.IO
open System.Net
open System.Net.Http
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let run, out, stories =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | run :: out :: stories -> run, out, stories
    | _ -> failwith "usage: sources.fsx <openings run folder> <out folder> <story> ..."

let wanted (result: Result<'T, string>) =
    match result with
    | Ok value -> value
    | Error error -> failwith error

let read (folder: string) = Images.readSet (Path.Combine(folder, "pages.jsonl")) |> wanted

let books =
    [ for story in stories do
          let parts = story.Replace('\\', '/').Split '/'
          let scenario, seed = parts[parts.Length - 2], int parts[parts.Length - 1]
          let folder = String.Join("/", Array.take (parts.Length - 2) parts)
          let _, _, pages = read folder |> List.find (fun (name, number, _) -> name = scenario && number = seed)
          let last = List.last pages
          let closing = Some(Option.defaultValue [] last.Arced @ [ BookClosed last.Number ])
          let closed = List.take (pages.Length - 1) pages @ [ { last with Arced = closing } ]
          $"{scenario}-{seed}", closed, Sequel.ofBook (Evolve.ofPages closed).Bible.Title closed |> wanted ]

let arcOf (pages: Page list) = (Evolve.ofPages pages).Arc

let sequels =
    read run |> List.collect (fun (name, seed, pages) -> arcOf pages |> Option.map (fun arc -> name, seed, arc) |> Option.toList)

// ---------- Words ----------

let common =
    set ("that this with from into have been were what when where which while their there them they then than will would could should must about before after between through under over only once more most some such each other another person party story book".Split ' ')

/// The content words of a text, cut to a rough stem; the party's and the book's own names are left out.
let words (without: Set<string>) (text: string) =
    Regex.Matches(text.ToLowerInvariant(), "[a-z]{4,}")
    |> Seq.map _.Value
    |> Seq.filter (common.Contains >> not)
    |> Seq.map (fun word -> Regex.Replace(word, "(ing|ers|ed|es|er|s|al)$", ""))
    |> Seq.filter (fun word -> word.Length > 2 && not (without.Contains word))
    |> Set.ofSeq

/// What an arc is about: its throughline, ending, act questions, fronts and turning points.
let plot (arc: Arc) =
    [ yield arc.Throughline
      yield arc.Ending
      for act in arc.Acts do
          yield act.Question
          yield act.Front.Name
          yield act.Front.Wants
      for beat in arc.Beats do
          if beat.Turn then
              yield beat.What ]
    |> String.concat "\n"

let jaccard (one: Set<string>) (other: Set<string>) =
    float (Set.intersect one other).Count / float (max 1 (Set.union one other).Count)

let mean (values: float list) = if values.IsEmpty then nan else (List.average values)

// ---------- The requests ----------

type Caught() =
    inherit HttpMessageHandler()
    member val Bodies: string list = [] with get, set

    override this.SendAsync(request, ct) =
        task {
            match request.Content with
            | null -> ()
            | content ->
                let! body = content.ReadAsStringAsync ct
                this.Bodies <- this.Bodies @ [ body ]

            return new HttpResponseMessage(HttpStatusCode.BadRequest, Content = new StringContent "{}")
        }

let texts (body: string) =
    use document = System.Text.Json.JsonDocument.Parse body

    [ for message in document.RootElement.GetProperty("messages").EnumerateArray() do
          let content = message.GetProperty "content"

          if content.ValueKind = System.Text.Json.JsonValueKind.String then
              content.GetString()
          else
              for part in content.EnumerateArray() do
                  part.GetProperty("text").GetString() ]
    |> List.map string
    |> List.last

Directory.CreateDirectory out |> ignore

let requests (name: string) (sequel: Sequel.Sequel) =
    let start = sequel.World.Locations[sequel.World.PartyLocation]
    let spine = ArcPrompts.spineUser sequel.World [] start + ArcPrompts.sequelSpine sequel
    let caught = new Caught()
    use http = new HttpClient(caught)
    let engine = Shared.create http Llm.defaults

    // The caught request is refused, so the page fails; only the request is wanted.
    try
        (Pipeline.sequelWith None engine sequel ignore CancellationToken.None).GetAwaiter().GetResult() |> ignore
    with _ ->
        ()

    let page = caught.Bodies |> List.tryHead |> Option.map texts |> Option.defaultValue "(not caught)"
    File.WriteAllText(Path.Combine(out, name + "-spine.txt"), spine)
    File.WriteAllText(Path.Combine(out, name + "-page.txt"), page)
    spine

/// Each line of a spine request under the part it belongs to.
let parts (request: string) =
    request.Replace("\r", "").Split '\n'
    |> Array.toList
    |> List.fold
        (fun (part, found) line ->
            let part =
                if line.StartsWith "- It was about this" || line.StartsWith "- It settled" then "QUOTED ARC"
                elif part = "QUOTED ARC" then "SEQUEL BRIEF"
                elif line.StartsWith "WORLD:" then "WORLD"
                elif line.StartsWith "HERE:" then "HERE"
                elif line.StartsWith "THE PARTY (" then "PARTY CONCEPTS"
                elif Regex.IsMatch(line, "^[A-Z][A-Z ]+[:(]") then Regex.Match(line, "^[A-Z ]+").Value.Trim()
                else part

            let named =
                match part with
                | "LORE" when line.Contains "In the earlier book" -> "LORE: the tale"
                | "LORE" -> "LORE: the world's"
                | other -> other

            part, (named, line) :: found)
        ("WORLD", [])
    |> snd
    |> List.rev

for name, pages, sequel in books do
    let request = requests name sequel
    let first = arcOf pages |> Option.get
    let names = sequel.World.Party |> List.map (fun id -> sequel.World.Characters[id].Name) |> String.concat " "
    let without = words Set.empty (names + " " + String.concat " " sequel.Fallen)
    let firstWords = words without (plot first)
    let byPart = parts request |> List.groupBy fst |> List.map (fun (part, lines) -> part, lines |> List.map snd |> String.concat "\n" |> words without)
    printfn "\n=== %s: spine request %d characters" name request.Length
    printfn "first: %s | %s" first.Throughline first.Ending

    for sequelName, seed, arc in sequels do
        if sequelName = name then
            let shared = Set.intersect firstWords (words without (plot arc))
            let stands (word: string) = byPart |> List.filter (fun (_, found) -> found.Contains word) |> List.map fst
            printfn "-- opening %d: %d of its %d plot words are the first book's" seed shared.Count (words without (plot arc)).Count

            for sources, found in shared |> Set.toList |> List.groupBy stands do
                printfn "   [%s] %s" (if sources.IsEmpty then "NOT IN THE REQUEST" else String.Join(", ", sources)) (String.Join(" ", found))

// ---------- The control: first books of the same opening, drafted apart ----------

let kind (name: string) = name.Split('-')[0]

let firsts =
    [ for folder in Directory.GetDirectories(Path.GetDirectoryName(Path.GetFullPath run)) do
          if File.Exists(Path.Combine(folder, "pages.jsonl")) && not (folder.Contains "-223-") then
              match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
              | Error _ -> ()
              | Ok found ->
                  for name, seed, pages in found do
                      let world = Evolve.ofPages (List.truncate 1 pages)

                      match world.Arc with
                      | Some arc -> (Path.GetFileName folder, name, seed), kind name, plot arc
                      | None -> () ]

let names = words Set.empty "Mira Bram Hilde Pip Ysolde Fenn"

printfn "\n=== control: %d first arcs; mean overlap (shared words / all words of the two)" firsts.Length

for opening, group in firsts |> List.groupBy (fun (_, kind, _) -> kind) do
    let found = group |> List.map (fun (_, _, text) -> words names text)

    if found.Length > 2 then
        let pairs =
            [ for one in 0 .. found.Length - 1 do
                  for other in one + 1 .. found.Length - 1 -> jaccard found[one] found[other] ]

        let others = firsts |> List.filter (fun (_, kind, _) -> kind <> opening) |> List.map (fun (_, _, text) -> words names text)
        let apart = [ for one in found do for other in others -> jaccard one other ]
        printfn "%s: %d arcs; two first books of it %.3f; with first books of other openings %.3f" opening found.Length (mean pairs) (mean apart)

        for name, pages, _ in books do
            if kind name = opening then
                let first = arcOf pages |> Option.get |> plot |> words names

                for sequelName, seed, arc in sequels do
                    if sequelName = name then
                        let own = words names (plot arc)
                        let higher = pairs |> List.filter (fun pair -> pair >= jaccard own first) |> List.length
                        printfn "   %s opening %d: with its own first book %.3f (%d%% of the pairs are as alike); with the others of it %.3f" name seed (jaccard own first) (100 * higher / pairs.Length) (mean (found |> List.map (jaccard own)))
