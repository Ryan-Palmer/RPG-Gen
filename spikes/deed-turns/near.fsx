/// Copies of saved stories, brought near their last moment: the last act's smaller events are marked as reached until the last one
/// is in reach, so that the game itself tells it (docs/design/deed-turns.md). Writes outside the repo only.
/// dotnet fsi spikes/deed-turns/near.fsx <stories folder to write> <file with lines: name | folder | story number | last page or ->
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1
let root = Store.StoriesRoot(DirectoryInfo(args[0]).FullName)

let read (folder: DirectoryInfo) =
    try
        match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
        | Ok story when story.Pages.Length > 1 -> [ story.Pages ]
        | _ ->
            RPGGen.Eval.StoryJudge.readStories folder.FullName
            |> Result.defaultValue []
            |> List.map (fun story -> List.ofSeq story.Pages)
    with _ -> []

let cut (text: string) = text.Substring(0, min 1500 text.Length)

for line in File.ReadAllLines args[1] |> Array.filter (String.IsNullOrWhiteSpace >> not) do
    let fields = line.Split '|' |> Array.map _.Trim()
    let pages = read (DirectoryInfo fields[1]) |> List.item (int fields[2])

    let pages =
        if fields[3] = "-" then pages else pages |> List.filter (fun page -> page.Number <= int fields[3])

    let world = Evolve.ofPages pages
    let arc = world.Arc.Value
    let act = arc.Acts |> List.maxBy _.Number
    let waiting = StoryArc.beatsOf act.Number arc |> List.filter (fun beat -> not beat.Turn && StoryArc.waiting beat)
    let missing = StoryArc.nodesForTurn world act - StoryArc.reachedNodes act.Number arc
    let last = List.last pages

    let near =
        { last with
            Events = last.Events @ (waiting |> List.truncate (max 0 missing) |> List.map (fun beat -> BeatReached(beat.Key, last.Number))) }

    let pages = List.truncate (pages.Length - 1) pages @ [ near ]
    let folder = Path.Combine(DirectoryInfo(args[0]).FullName, fields[0])
    Directory.CreateDirectory folder |> ignore

    File.WriteAllText(
        Path.Combine(folder, "story.json"),
        Json.serialize {| LogVersion = Store.currentLogVersion; Id = fields[0]; Title = world.Bible.Title; Seed = 7UL; Created = DateTimeOffset.Now |})

    File.Delete(Path.Combine(folder, "pages.jsonl"))
    pages |> List.iter (Store.append root fields[0] >> ignore)

    match Store.load root fields[0] with
    | Error error -> printfn "%s: %A" fields[0] error
    | Ok story ->
        // Every event in the page's own list: the side files are not written.
        let world = Evolve.ofPages story.Pages
        let arc = world.Arc.Value
        let here (id: LocationId) = World.tryLocation id world |> Option.map _.Name |> Option.defaultValue "?"
        printfn "\n######## %s: %d pages, same world %b, detailed %b, in reach %b, fight %b, moment %A" fields[0] story.Pages.Length (Evolve.ofPages pages = world) act.Detailed (StoryArc.turnInReach world act.Number arc) world.Combat.IsSome world.Moment
        printfn "QUESTION: %s\nEVENT: %s" arc.Ending (StoryArc.turnOf act.Number arc |> Option.map _.What |> Option.defaultValue "none")
        printfn "PARTY: %s" (world.Party |> List.choose (fun id -> World.tryCharacter id world) |> List.map (fun who -> $"{who.Name} ({who.Concept}; {who.Hp.Current}/{who.Hp.Max})") |> String.concat "; ")
        printfn "AT: %s; ways: %s" (here world.PartyLocation) (World.tryLocation world.PartyLocation world |> Option.map (fun place -> place.Exits |> List.map (fun way -> here way.To) |> String.concat ", ") |> Option.defaultValue "")
        printfn "HERE: %s" (world.Characters.Values |> Seq.filter (fun who -> who.Location = world.PartyLocation && not (List.contains who.Id world.Party)) |> Seq.map (fun who -> $"{who.Name} [{who.Attitude}, {who.Life}]") |> String.concat "; ")
        printfn "OWNERS: %s" (Deeds.facing world |> Option.map (fun facing -> facing.Owners |> List.map _.Name |> String.concat ", ") |> Option.defaultValue "none")
        for page in story.Pages |> List.skip (story.Pages.Length - 2) do
            printfn "PAGE %d: %s" page.Number (cut page.Narration)
