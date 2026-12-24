/// #432, no model: for every saved story, what the players know of what the arc made, by the old rule (any one word of the name)
/// and by this build's. Writes one line for each secret the two rules open on different pages.
///   dotnet fsi spikes/secret-names-432/compare.fsx <out.jsonl> [<stories folder>]     (after dotnet build RPGGen.slnx)
/// With a stories folder it reads saved stories of the app instead of the eval runs: counts only, no names.
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = List.ofArray fsi.CommandLineArgs |> List.tail

/// `Old`, `New`: the first page after which the players know it; None: never in the saved pages.
type Row =
    { Run: string; Story: string; Kind: string; Name: string; Pages: int; Old: int option; New: int option; OldText: string; NewText: string }

let shown (page: Page) =
    page.Narration :: page.Summary :: (page.Shot |> Option.map _.Shot |> Option.toList) @ (page.Asides |> Option.defaultValue [] |> List.map _.Answer)

let mute (page: Page) = { page with Narration = ""; Summary = ""; Shot = None; Asides = None }

let kindAndName (world: World) (entity: EntityRef) =
    match entity with
    | EntityRef.Character id -> "person", world.Characters[id].Name
    | EntityRef.Location id -> "place", world.Locations[id].Name
    | EntityRef.Item id -> "thing", world.Items[id].Name
    | EntityRef.Quest _ -> "quest", ""

let near (name: string) (text: string) =
    match Cues.namingWords name |> List.tryFind (fun word -> PlayersView.named word text) with
    | None -> text.Substring(0, min 100 text.Length)
    | Some word ->
        let at = Regex.Match(text, Cues.boundedPattern "A-Za-z0-9" word).Index
        let start = max 0 (at - 80)
        text.Substring(start, min 170 (text.Length - start)).Replace("\n", " ")

let rows run story (pages: Page list) =
    let steps =
        [ for count in 1 .. pages.Length do
              let before = List.truncate count pages
              let world = Evolve.ofPages before
              // Every secret that neither the party's hands nor their feet have opened.
              let closed = PlayersView.unrevealed (List.map mute before) "" world
              let texts = before |> List.collect shown
              let old = closed |> Set.filter (fun entity -> not (texts |> List.exists (PlayersView.named (snd (kindAndName world entity)))))
              count - 1, world, closed, old, PlayersView.unrevealed before "" world ]

    let secrets = steps |> List.collect (fun (_, _, closed, _, _) -> Set.toList closed) |> List.distinct
    let made entity = steps |> List.pick (fun (_, world, closed, _, _) -> if closed.Contains entity then Some(kindAndName world entity) else None)

    [ for entity in secrets do
          let kind, name = made entity
          let from = steps |> List.skipWhile (fun (_, _, closed, _, _) -> not (closed.Contains entity))
          let first pick = from |> List.tryPick (fun (index, _, _, old, now) -> if Set.contains entity (pick (old, now)) then None else Some index)
          let old, now = first fst, first snd
          // The last words up to that page that hold one of the name's words, in any case: a page before the arc made it may have used it.
          let text at =
              at
              |> Option.map (fun index ->
                  pages |> List.truncate (index + 1) |> List.rev |> List.collect shown
                  |> List.tryPick (fun text -> if PlayersView.named name text then Some(near name text) elif PlayersView.mayTell (entity, name) text then Some text else None)
                  |> Option.defaultValue "?")
              |> Option.defaultValue ""
          { Run = run; Story = story; Kind = kind; Name = name; Pages = pages.Length; Old = old; New = now; OldText = text old; NewText = text now } ]

let guarded name work = try work () with error -> eprintfn "%s: %s" name error.Message; []

let all =
    match args with
    | [ _; stories ] ->
        Directory.GetDirectories stories
        |> List.ofArray
        |> List.collect (fun folder ->
            guarded "a story" (fun () ->
                match Store.load (Store.StoriesRoot stories) (Path.GetFileName folder) with
                | Ok story -> rows "own" "own" story.Pages
                | Error _ -> []))
    | _ ->
        Directory.GetDirectories @"I:\Repos\RPGGen\evals\runs"
        |> List.ofArray
        |> List.map (fun folder -> Path.Combine(folder, "pages.jsonl"))
        |> List.filter File.Exists
        |> List.collect (fun path ->
            let run = Path.GetFileName(Path.GetDirectoryName path)
            guarded run (fun () ->
                match Images.readSet path with
                | Error _ -> []
                | Ok stories -> stories |> List.collect (fun (scenario, seed, pages) -> rows run $"{scenario}-s{seed}" pages)))

let differ = all |> List.filter (fun row -> row.Old <> row.New)
if args.Length = 1 then File.WriteAllLines(args.Head, differ |> List.map Json.serialize)

for kind in [ "person"; "place"; "thing" ] do
    let some = all |> List.filter (fun row -> row.Kind = kind)
    let count keep = some |> List.filter keep |> List.length
    let later (row: Row) = match row.Old, row.New with Some old, Some now -> now > old | _ -> false
    printfn "%s: %d secrets; known by the old rule %d, by the new %d; later %d, no longer %d, earlier or only now %d" kind some.Length
        (count _.Old.IsSome) (count _.New.IsSome) (count later) (count (fun row -> row.Old.IsSome && row.New.IsNone))
        (count (fun row -> match row.Old, row.New with None, Some _ -> true | Some old, Some now -> now < old | _ -> false))

