// #425 and #493: every being a page made, beside every living one the story had already, wherever and whenever it was made:
// is the name the same, nearly the same, or the look nearly the same? No model. The cases, with story text, go to the ignored file.
//   dotnet fsi spikes/known-already-425/count.fsx <cases.json> [<first run stamp>]
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let since = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261224"

type Case =
    { N: int
      Run: string
      Story: string
      Page: int
      FirstPage: int
      First: string
      Made: string
      Name: string
      Look: float
      SamePlace: bool
      /// The first one is where the party stood before the page.
      WithParty: bool
      IsNamed: bool
      IsPlans: bool
      SameBlock: bool
      Together: int
      Round: bool
      Fought: bool
      FirstLook: string
      MadeLook: string
      Input: string
      Before: string
      Beat: string
      Told: string }

let plain = set [ "with"; "that"; "their"; "from"; "into"; "like"; "eyes"; "wearing"; "holding"; "figure"; "dark"; "heavy"; "human"; "humanoid" ]

let words (text: string) =
    Regex.Matches(text.ToLowerInvariant(), "[a-z]{4,}") |> Seq.map _.Value |> Seq.filter (plain.Contains >> not) |> Set.ofSeq

let kindKey (name: string) = Regex.Replace(Names.nameKey name, @"\s*\b\d+\b", "").Trim()
let parts (name: string) = (kindKey name).Split ' ' |> Set.ofArray

let nameLikeness (first: string) (made: string) =
    if kindKey first = kindKey made then "same"
    elif Set.isSubset (parts first) (parts made) || Set.isSubset (parts made) (parts first) then "part"
    elif not (Set.intersect (parts first) (parts made)).IsEmpty then "a word"
    else "other"

/// Shared words over the words of the shorter look.
let lookLikeness (first: Character) (made: Character) =
    let one, two = words $"{first.Concept} {first.Visual}", words $"{made.Concept} {made.Visual}"
    let least = min one.Count two.Count
    if least < 3 then 0.0 else float (Set.intersect one two).Count / float least

let plans (world: World) =
    (world.Arc |> Option.map _.Cast |> Option.toList |> List.concat) @ (world.Sides |> List.collect _.Cast)

let casesOf (run: string) (story: string) (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    let bornOn =
        [ for page in pages do
              for event in Evolve.pageEvents page do
                  match event with
                  | CharacterCreated one -> yield one.Id, page.Number
                  | _ -> () ]
        |> Map.ofList

    let fights =
        [ for page in pages do
              for event in Evolve.pageEvents page do
                  match event with
                  | FightBegan fight -> yield page.Number, fight.Order |> List.map _.Id |> Set.ofList
                  | _ -> () ]

    [ for index, page in List.indexed pages do
          let before, after = worlds[index], worlds[index + 1]

          if page.Number > 0 then
              let made =
                  Evolve.pageEvents page
                  |> List.choose (function
                      | CharacterCreated one when one.Kind = NonPlayer -> Some one
                      | _ -> None)

              for one in made do
                  for first in before.Characters.Values do
                      if first.Kind = NonPlayer && first.Life <> Dead then
                          let name, look = nameLikeness first.Name one.Name, lookLikeness first one

                          if name = "same" || name = "part" || look >= 0.5 then
                              { N = 0
                                Run = run
                                Story = story
                                Page = page.Number
                                FirstPage = bornOn[first.Id]
                                First = first.Name
                                Made = one.Name
                                Name = name
                                Look = look
                                SamePlace = first.Location = one.Location
                                WithParty = first.Location = before.PartyLocation
                                IsNamed = Names.isNamedPerson one.Name
                                IsPlans = plans after |> List.exists (fun entry -> StoryArc.entityOf entry |> List.singleton |> List.choose id |> List.exists (fun entity -> entity = EntityRef.Character first.Id || entity = EntityRef.Character one.Id))
                                SameBlock = first.StatBlock = one.StatBlock
                                Together = made |> List.filter (fun other -> kindKey other.Name = kindKey one.Name) |> List.length
                                Round = page.Round.IsSome
                                Fought = fights |> List.exists (fun (number, order) -> number >= page.Number && order.Contains first.Id && order.Contains one.Id)
                                FirstLook = $"{first.Concept} | {first.Visual} | {first.Description}"
                                MadeLook = $"{one.Concept} | {one.Visual}"
                                Input = page.Input
                                Before = pages[index - 1].Narration
                                Beat = page.Beat
                                Told = page.Narration } ]

/// A run that plays a saved story on copies its first pages: those were written by an older build and are left out. Read as text,
/// so that runs this build cannot read count too.
let older =
    (Directory.GetDirectories runs |> Array.filter (fun run -> not (run.Contains "sheet-2-")))
    |> Array.filter (fun folder -> string (Path.GetFileName folder) < since)
    |> Array.collect (fun folder -> Directory.GetFiles(folder, "*.jsonl"))
    |> Array.Parallel.collect (fun file ->
        [| for line in File.ReadLines file do
               for told in Regex.Matches(line, "\"Narration\":\"((?:[^\"\\\\]|\\\\.)*)\"") do
                   try yield System.Text.Json.JsonSerializer.Deserialize<string>("\"" + told.Groups[1].Value + "\"") with _ -> () |])
    |> Set.ofArray

let isFresh (told: string) = not (older.Contains told)

let stories =
    (Directory.GetDirectories runs |> Array.filter (fun run -> not (run.Contains "sheet-2-")))
    |> Array.map (fun folder -> string (Path.GetFileName folder), Path.Combine(folder, "pages.jsonl"))
    |> Array.filter (fun (run, file) -> run >= since && File.Exists file)
    |> Array.Parallel.collect (fun (run, file) ->
        try
            match Images.readSet file with
            | Ok stories -> [| for scenario, seed, pages in stories -> run, $"{scenario} s{seed}", pages |]
            | Error _ -> [| run, "unreadable", [] |]
        with _ -> [| run, "unreadable", [] |])

let pages =
    stories
    |> Array.collect (fun (_, _, pages) -> pages |> List.filter (fun page -> page.Number > 0) |> List.toArray)
    |> Array.filter (fun page -> isFresh page.Narration)
    |> Array.distinctBy (fun page -> page.Input, page.Narration)

let made = pages |> Array.sumBy (fun page -> Evolve.pageEvents page |> List.filter (function CharacterCreated one -> one.Kind = NonPlayer | _ -> false) |> List.length)

let cases =
    stories
    |> Array.toList
    |> List.collect (fun (run, story, pages) -> if pages.IsEmpty then [] else casesOf run story pages)
    |> List.filter (fun one -> isFresh one.Told)
    |> List.distinctBy (fun one -> one.Told, one.First, one.Made, one.MadeLook)
    |> List.mapi (fun index one -> { one with N = index + 1 })

File.WriteAllText(fsi.CommandLineArgs[1], Json.serialize cases)
let unreadable = stories |> Array.filter (fun (_, story, _) -> story = "unreadable") |> Array.length
printfn $"pages of older runs {older.Count}"
printfn $"runs {stories |> Array.map (fun (run, _, _) -> run) |> Array.distinct |> Array.length}, unreadable {unreadable}; different turn pages {pages.Length}; beings made {made}; pairs {cases.Length}"

for (name, place, plan), some in cases |> List.groupBy (fun one -> one.Name, (if one.SamePlace then "same place" else "other place"), one.IsPlans) |> List.sortBy fst do
    printfn $"name %-7s{name} %-12s{place} plan's {plan}: {some.Length} pairs, on {some |> List.distinctBy (fun one -> one.Told, one.Made) |> List.length} new ones, fought {some |> List.filter _.Fought |> List.length}"
