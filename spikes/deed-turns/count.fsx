/// How turning points came in saved stories (docs/design/deed-turns.md): on arrival or during a stay, and what the heroes had
/// done at that place. Also what the last pages of closed books rest on. No model; prints counts and ids, no page's words.
/// dotnet fsi spikes/deed-turns/count.fsx <first day, yyyymmdd> <file for the words, in .run> <folder> ...
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1
let firstDay = args[0]
let wordsFile = args[1]

let folders =
    args[2..]
    |> Seq.collect (fun root -> Directory.EnumerateFiles(root, "pages.jsonl", SearchOption.AllDirectories))
    |> Seq.map (fun file -> DirectoryInfo(Path.GetDirectoryName file))

let day (folder: DirectoryInfo) =
    let found = Regex.Match(folder.FullName.Replace('\\', '/'), @"/(2026\d{4})-\d{6}")
    if found.Success then found.Groups[1].Value else "?"

type Turned =
    { Story: string
      Day: string
      Page: int
      Act: int
      Acts: int
      What: string
      How: string // press | due | read (the question over a finished page found it told)
      Moved: bool // the party came there on this page
      Journey: bool
      Before: int // turn pages before this one, running, that ended at the place
      Won: int // party rolls won at the place on those pages and this one
      Lost: int
      Hits: int
      Cast: int
      WonHere: int // on this page alone
      LostHere: int
      Input: string
      BeatWords: string
      Earlier: string list }

let has (key: string) (page: Page) = page.Timings.TryFind key |> Option.exists (fun value -> value > 0.0)

let rolls (party: CharacterId list) (page: Page) =
    let mine id = List.contains id party

    page.Rolls
    |> List.choose (function
        | Checked(who, _, _, _, success) when mine who -> Some success
        | Contested(who, _, _, _, wins) when mine who -> Some wins
        | Attacked(who, _, _, _, _, hit, _, _) when mine who -> Some hit
        | _ -> None)

let casts (page: Page) =
    page.Actions |> List.filter (fun action -> action.Kind.IsCast || action.Kind.IsUseFeature) |> List.length

type Saved =
    { Name: string
      Pages: Page list
      World: World
      Day: string }

/// A server's story folder, or an eval run, whose one file holds the pages of all its stories.
let read (folder: DirectoryInfo) =
    let one name pages =
        { Name = name
          Pages = pages
          World = Evolve.ofPages pages
          Day = day folder }

    try
        match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
        | Ok story -> [ one folder.Name story.Pages ]
        | Error _ ->
            RPGGen.Eval.StoryJudge.readStories folder.FullName
            |> Result.defaultValue []
            |> List.map (fun story -> one $"{folder.Name}/{story.Scenario}-{story.Seed}" (List.ofSeq story.Pages))
    with _ ->
        []

let stories =
    [ for folder in folders do
          if day folder = "?" || day folder >= firstDay then
              yield! read folder |> List.filter (fun story -> story.Pages.Length > 1 && story.World.Arc.IsSome) ]

let turned (story: Saved) =
    let pages = Array.ofList story.Pages
    let worlds = Pacing.worldsOf story.Pages |> Array.ofList
    let arc = story.World.Arc.Value

    [ for index in 1 .. pages.Length - 1 do
          let page = pages[index]
          let events = Evolve.pageEvents page

          for event in events do
              match event with
              | BeatReached(key, _) ->
                  match StoryArc.tryBeat key arc with
                  | Some beat when beat.Turn ->
                      let place = worlds[index].PartyLocation
                      let before = worlds[index - 1].PartyLocation

                      let stay =
                          [ index - 1 .. -1 .. 0 ] |> List.takeWhile (fun at -> worlds[at].PartyLocation = place)

                      let read = index :: stay
                      let all = read |> List.collect (fun at -> rolls worlds[at].Party pages[at])
                      let here = rolls worlds[index].Party page
                      let given = events |> List.exists (function BeatGiven(k, _) -> k = key | _ -> false)

                      yield
                          { Story = story.Name
                            Day = story.Day
                            Page = page.Number
                            Act = beat.Act
                            Acts = arc.Acts.Length
                            What = beat.What
                            How = (if has "eventpress" page && given then "press" elif given then "due" else "read")
                            Moved = before <> place
                            Journey = events |> List.exists _.IsRoadTaken
                            Before = stay.Length
                            Won = all |> List.filter id |> List.length
                            Lost = all |> List.filter not |> List.length
                            Hits = read |> List.sumBy (fun at -> pages[at].Rolls |> List.filter _.IsAttacked |> List.length)
                            Cast = read |> List.sumBy (fun at -> casts pages[at])
                            WonHere = here |> List.filter id |> List.length
                            LostHere = here |> List.filter not |> List.length
                            Input = page.Input
                            BeatWords = page.Beat
                            Earlier =
                              [ max 1 (index - 3) .. index - 1 ]
                              |> List.map (fun at -> $"p{pages[at].Number} TYPED: {pages[at].Input} || {pages[at].Summary}") }
                  | _ -> ()
              | _ -> () ]

let found =
    stories
    |> List.collect turned
    // Replays and copies hold the same page again.
    |> List.distinctBy (fun turn -> turn.What, turn.Input, turn.BeatWords)

let share (all: Turned list) test = $"{all |> List.filter test |> List.length} of {all.Length}"

let table (title: string) (all: Turned list) =
    printfn "\n%s: %d turning points in %d stories" title all.Length (all |> List.distinctBy _.Story |> List.length)

    for how in [ "press"; "due"; "read" ] do
        printfn "  how %s: %d" how (all |> List.filter (fun turn -> turn.How = how) |> List.length)

    printfn "  on the page that arrives: %s (a journey: %s)" (share all _.Moved) (share all _.Journey)
    printfn "  after one page there (the arriving page): %s" (share all (fun turn -> turn.Before = 1))
    printfn "  after two or more: %s" (share all (fun turn -> turn.Before >= 2))
    printfn "  the heroes had won no roll, struck no blow and cast nothing there: %s" (share all (fun turn -> turn.Won + turn.Hits + turn.Cast = 0))
    printfn "  ... and had not even tried one: %s" (share all (fun turn -> turn.Won + turn.Lost + turn.Hits + turn.Cast = 0))
    printfn "  a roll won on that very page: %s; lost and none won: %s" (share all (fun turn -> turn.WonHere > 0)) (share all (fun turn -> turn.WonHere = 0 && turn.LostHere > 0))

printfn "stories with a plan: %d" stories.Length
table "all" found
// Many runs begin at the same saved page: of each plan the first that was played.
let plans = found |> List.sortBy (fun turn -> turn.Day, turn.Story) |> List.distinctBy _.What
table "one of each plan" plans
table "28 December on (the press and the mended hold)" (found |> List.filter (fun turn -> turn.Day >= "20261228" || turn.Day = "?"))
table "the last act of its book" (found |> List.filter (fun turn -> turn.Act = turn.Acts))
table "in stories of 40 pages or more" (found |> List.filter (fun turn -> stories |> List.exists (fun story -> story.Name = turn.Story && story.Pages.Length >= 40)))

let closed =
    stories
    |> List.filter (fun story -> StoryArc.closed story.World)
    |> List.distinctBy (fun story -> (List.last story.Pages).Narration)

printfn "\nclosed books: %d" closed.Length

for story in closed do
    let last = List.last story.Pages
    let made = rolls story.World.Party last
    let settled = story.World.Arc |> Option.bind StoryArc.settledOn
    let unsolved = Regex.IsMatch(last.Beat, @"\b(mystery|unsolved|unknown|unanswered|never (learn|know|knew|found)|remain(s|ed)?)\b", RegexOptions.IgnoreCase)
    printfn "  %s %s p%d: settled on %A, rolls won %d lost %d, beat says unsolved: %b" story.Day story.Name last.Number settled (made |> List.filter id |> List.length) (made |> List.filter not |> List.length) unsolved

File.WriteAllLines(
    wordsFile,
    [ for turn in plans |> List.sortBy (fun turn -> turn.Day, turn.Story, turn.Page) do
          yield $"## {turn.Day} {turn.Story} p{turn.Page} act {turn.Act}/{turn.Acts} {turn.How} moved:{turn.Moved} before:{turn.Before} won:{turn.Won} lost:{turn.Lost}"
          yield $"PLAN: {turn.What}"
          yield! turn.Earlier
          yield $"TYPED: {turn.Input}"
          yield $"BEAT: {turn.BeatWords}"
          yield ""
      for story in closed do
          let last = List.last story.Pages
          yield $"## LAST {story.Name} p{last.Number}"
          yield $"ENDING QUESTION: {story.World.Arc.Value.Ending}"
          yield $"TYPED: {last.Input}"
          yield $"BEAT: {last.Beat}"
          yield "" ]
)
