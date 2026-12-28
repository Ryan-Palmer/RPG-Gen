// What an ordinary story's reviser and night step are sent, and what code reads of its arc: one line of hashes for each saved
// page. No model. Run it in each of two checkouts, each built, and compare the files (docs/design/campaign-file.md).
// Usage: dotnet fsi spikes/campaign-515/same.fsx <main checkout, with stories/ and evals/runs/> <out.tsv>
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"
open System
open System.IO
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let main = fsi.CommandLineArgs[1]
let out = fsi.CommandLineArgs[2]
let hash (text: string) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes text)).Substring(0, 24)
let bad = ref 0
let stories =
    [ let root = Store.StoriesRoot(Path.Combine(main, "stories"))
      for folder in Directory.GetDirectories(Path.Combine(main, "stories")) do
          match Store.loadWith ignore root (string (Path.GetFileName folder)) with
          | Ok story -> yield Path.GetFileName folder, story.Pages
          | Error _ -> Interlocked.Increment bad |> ignore
      for folder in Directory.GetDirectories(Path.Combine(main, "evals", "runs")) do
          let file = Path.Combine(folder, "pages.jsonl")
          if File.Exists file && File.ReadAllText(file).Contains "ArcDrafted" then
              match (try Images.readSet file with _ -> Error Unchecked.defaultof<_>) with
              | Ok found -> for scenario, seed, pages in found do yield $"{Path.GetFileName folder}/{scenario}/{seed}", List.ofSeq pages
              | Error _ -> Interlocked.Increment bad |> ignore ]
let engine = Shared.create (new Net.Http.HttpClient()) Llm.defaults
let nights (pages: Page list) =
    let asked = Collections.Concurrent.ConcurrentQueue<string>()
    let writer =
        { ArcStep.writer engine with
            Nights = fun afters people prompt _ ->
                asked.Enqueue(String.concat "|" (afters @ people) + prompt)
                Task.FromResult(Error "none") }
    let events, _ = (NightStep.step writer pages CancellationToken.None).Result
    String.concat "\n" asked, Json.serialize events
let lines =
    stories
    |> List.toArray
    |> Array.Parallel.collect (fun (name, pages) ->
        [| for count in 1 .. pages.Length do
               let pages = List.truncate count pages
               let line =
                   try
                       let world = Evolve.ofPages pages
                       match world.Arc with
                       | None -> None
                       | Some arc ->
                           let causes = [ ActBreak 1; Drift 8 ] @ Option.toList (StoryArc.trigger pages)
                           let revise =
                               causes |> List.map (fun cause -> ArcPrompts.reviseUser world pages arc cause + $"%A{ArcStep.reviseIds world cause}")
                           let asked, events = nights pages
                           // The night's prompt too where the act's nights are written already.
                           let act = StoryArc.current arc
                           let again =
                               match act with
                               | Some act -> nights (pages @ []) |> fst
                               | None -> ""
                           let rest =
                               String.concat "\n" [ Json.serialize (StoryArc.aim world |> Option.toList); $"%A{StoryArc.trigger pages}"; Json.serialize (StoryArc.atParty world); Json.serialize (StoryArc.lost world)
                                                    (if count = 1 then Json.serialize (RPGGen.Server.DmScreen.ofPage false Evolve.empty pages.Head []) else "") ]
                           let user = ArcPrompts.reviseUser world pages arc (ActBreak 1)
                           Some $"{name}\t{count - 1}\t{revise |> String.concat (string '\000') |> hash}\t{hash asked}\t{asked.Length}\t{hash (events + again)}\t{hash rest}\t{hash (Json.serialize world)}\t{user.Length}\t{(Slice.resolversState false world pages).Length}"
                   with error -> Some $"{name}\t{count - 1}\tFAILED {error.GetType().Name}"
               match line with Some line -> yield line | None -> () |])
File.WriteAllLines(out, Array.sort lines)
printfn "stories %d unread %d pages %d" stories.Length bad.Value lines.Length
