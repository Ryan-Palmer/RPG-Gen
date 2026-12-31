// Offline, no model: how often a new enemy stands for a group, and how many foes a fight begins with, by difficulty
// (docs/design/gangs.md). Reads whole stories (a run's pages.jsonl, or a folder of stories). A page told in two runs counts once.
// Usage: dotnet fsi spikes/gangs-582/count.fsx <report file> <folder of stories> [...]
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let report, roots = fsi.CommandLineArgs[1], fsi.CommandLineArgs |> Array.skip 2 |> Array.toList
let has pattern (text: string) = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)

let collective = "band|gang|pack|group|wave|crew|party|squad|patrol|mob|horde|company|pair|trio|handful|number|dozen|line|swarm|cluster|knot|troop"
let number = "two|three|four|five|six|seven|eight|nine|ten|a dozen|several|many|half a dozen|[2-9]"
let irregular = Map [ "wolves", "wolf"; "men", "man"; "women", "woman"; "thieves", "thief"; "people", "person"; "dwarves", "dwarf"; "elves", "elf"; "folk", "person"; "undead", "undead" ]

/// Words that end in s and are one: a name such as "Captain Voss" or a boss.
/// Every ninth of those not marked is printed, to read for misses.
let sampled = 9

let isPlural (word: string) =
    let word = word.ToLowerInvariant()
    irregular.ContainsKey word || (word.Length > 3 && word.EndsWith 's' && not (has "(ss|us|is|as|os)$" word))

let headOf (name: string) =
    let first = Regex.Split(name, @"\s+(?:of|with|from|in|at|on|by|and)\s+|,|\(") |> Array.head
    first.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries) |> Array.tryLast |> Option.defaultValue ""

/// "The Toll-Takers", "Guards", "Pack of Wolves"; a swarm is one creature by its stat block.
let groupName (character: Character) =
    let name = character.Name
    not (name.Contains "'s ")
    && not (character.StatBlock |> Option.exists _.StartsWith("swarm"))
    && (isPlural (headOf name) && (not (Names.isNamedPerson name) || name.StartsWith "The ")
        || has $@"^(?:the |a |an )?(?:\w+ )?(?:{collective})\b" (headOf name))

/// Its look or concept tells of several: "Rough-looking men with notched blades", "a group of ...".
let groupLook (character: Character) =
    [ character.Visual; character.Concept ]
    |> List.exists (fun text ->
        has $@"^\W*(?:a |an |the )?(?:\w+ )?(?:{collective}) of\b" text
        || has $@"^\W*(?:(?:{number})\s+)?(?:[\w-]+,?\s+(?:and\s+)?){{0,3}}(?:men|women|people|figures|creatures|goblins|bandits|raiders|guards|wolves|thugs|warriors|soldiers|cultists|skeletons|zombies|rats)\b" text)

let plurals (noun: string) =
    let noun = noun.ToLowerInvariant()
    [ noun + "s"; noun + "es"; (if noun.EndsWith "f" then noun[.. noun.Length - 2] + "ves" else noun + "s"); Regex.Replace(noun, "man$", "men"); Regex.Replace(noun, "y$", "ies") ]
    |> List.filter ((<>) noun)
    |> List.distinct

/// The page counts them: "three goblins", "a wave of goblin raiders", by the last word of the name or the block's kind.
let countedOnPage (character: Character) (text: string) =
    let nouns = [ headOf character.Name; (defaultArg character.StatBlock "x").Split('-') |> Array.head ] |> List.filter (fun noun -> noun.Length > 2)
    let words = nouns |> List.collect (fun noun -> (if isPlural noun then [ noun.ToLowerInvariant() ] else []) @ plurals noun) |> List.map Regex.Escape |> String.concat "|"
    has $@"\b(?:{number}|(?:{collective}) of)\s+(?:[\w-]+,?\s+){{0,3}}(?:{words})\b" text

type Arrival =
    { Story: string; Page: int; Difficulty: string; Name: string; Block: string; Hp: int; How: string
      ByName: bool; ByLook: bool; ByPage: bool; Alike: int; Look: string; Text: string }

type Fight =
    { Difficulty: string; Heroes: int; Level: int; Foes: string list; Later: int; Ended: string; Budget: int; Xp: int; Known: bool; Group: bool; Story: string; Page: int }

/// A run keeps every page in its own pages.jsonl; the story folders of a run that plays saved pages on are empty.
let ofRun (run: string) =
    let difficulty (story: string) =
        let path = Path.Combine(run, "stories", story, "story.json")
        if File.Exists path then
            match Json.deserialize<StoryHeader> (File.ReadAllText path) with
            | Ok header -> header.Difficulty
            | Error _ -> None
        else None

    [ for text in File.ReadLines(Path.Combine(run, "pages.jsonl")) do
          match Json.deserialize<Scorecard.SavedPage> text with
          | Ok saved -> $"{saved.Scenario}-s{saved.Seed}", saved.Page
          | Error error -> eprintfn $"left out a page of {run}: {error[.. min 120 (error.Length - 1)]}" ]
    |> List.groupBy fst
    |> List.map (fun (story, pages) -> $"{Path.GetFileName run}/{story}", difficulty story, pages |> List.map snd |> List.sortBy _.Number)

let ofFolder (root: string) =
    [ for folder in Directory.GetDirectories root do
          match Store.loadWith ignore (Store.StoriesRoot root) (Path.GetFileName folder) with
          | Ok story when not story.Pages.IsEmpty -> $"by hand/{Path.GetFileName folder}", story.Header.Difficulty, story.Pages
          | Ok _ -> ()
          | Error error -> eprintfn $"left out {folder}: {error[.. min 120 (error.Length - 1)]}" ]

let stories = roots |> List.collect (fun root -> if File.Exists(Path.Combine(root, "pages.jsonl")) then ofRun root else ofFolder root)

let _, arrivals, fights, pagesRead =
    ((Set.empty, [], [], 0), stories)
    ||> List.fold (fun (seen, arrivals, fights, count) (name, asked, pages) ->
        let difficulty = asked |> Option.map string |> Option.defaultValue "none"
        let befores = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        ((seen, arrivals, fights, count), List.zip pages (List.take pages.Length befores))
        ||> List.fold (fun (seen, arrivals, fights, count) (page, before) ->
            let key = $"{page.Input}|{page.Narration}"
            if seen |> Set.contains key then
                seen, arrivals, fights, count
            else
                let events = Evolve.pageEvents page
                let after = Evolve.fold before events
                let text = $"{page.Beat}\n{page.Narration}"

                let hostile =
                    events
                    |> List.choose (function
                        | CharacterCreated character when character.Kind = NonPlayer && character.Attitude = Hostile -> Some(character, "made")
                        | AttitudeChanged(who, Hostile) when before.Characters.ContainsKey who -> Some(before.Characters[who], "turned")
                        | _ -> None)

                let found =
                    hostile
                    |> List.map (fun (character, how) ->
                        { Story = name; Page = page.Number; Difficulty = difficulty; Name = character.Name
                          Block = defaultArg character.StatBlock "none"; Hp = character.Hp.Max; How = how
                          ByName = groupName character; ByLook = groupLook character; ByPage = countedOnPage character text
                          Alike = hostile |> List.filter (fun (other, _) -> other.StatBlock = character.StatBlock) |> List.length
                          Look = character.Visual + ". " + character.Concept; Text = page.Beat })

                let begun =
                    events
                    |> List.tryPick (function FightBegan fight -> Some fight | _ -> None)
                    |> Option.map (fun fight ->
                        let foes = fight.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.choose (fun one -> after.Characters.TryFind one.Id |> Option.orElse (before.Characters.TryFind one.Id))
                        let heroes = World.heroes after
                        let later =
                            pages |> List.filter (fun later -> later.Number > page.Number)
                            |> List.collect Evolve.pageEvents
                            |> List.takeWhile (function FightEnded _ -> false | _ -> true)
                            |> List.filter (function CombatantJoined one -> one.Side = FoeSide | _ -> false) |> List.length
                        let ended =
                            pages |> List.filter (fun later -> later.Number >= page.Number)
                            |> List.collect Evolve.pageEvents
                            |> List.tryPick (function FightEnded ending -> Some $"{ending}" | _ -> None)
                            |> Option.defaultValue "goes on"

                        { Ended = ended; Difficulty = difficulty; Heroes = heroes.Length; Level = heroes |> List.map _.Level |> List.fold max 1
                          Foes = foes |> List.map (fun foe -> defaultArg foe.StatBlock "none"); Later = later
                          Budget = Encounter.budget (Encounter.tierFor asked) before; Xp = foes |> List.sumBy Encounter.xp
                          Known = page.Number = 0; Group = foes |> List.exists (fun foe -> groupName foe || groupLook foe || countedOnPage foe text)
                          Story = name; Page = page.Number })

                Set.add key seen, arrivals @ found, fights @ Option.toList begun, count + 1))

let say = new StreamWriter(report)
let line (text: string) = say.WriteLine text; printfn $"{text}"
line $"{roots.Length} folders of stories given, {roots |> List.filter Directory.Exists |> List.length} there"
line $"{stories.Length} stories, {pagesRead} different pages"
let arrive = arrivals |> List.filter (fun one -> one.Page > 0)
let madeNew = arrive |> List.filter (fun one -> one.How = "made") |> List.length
line $"\nNew foes after the opening: {arrive.Length} ({madeNew} made, the rest turned)"
for label, test in
    [ "group by its name", (fun one -> one.ByName); "by its look or concept", (fun one -> one.ByLook); "the page counts several of its kind", (fun one -> one.ByPage)
      "any of the three", (fun one -> one.ByName || one.ByLook || one.ByPage)
      "any, and only one of its block came", (fun one -> (one.ByName || one.ByLook || one.ByPage) && one.Alike = 1)
      "4 HP commoner and by name or look a group", (fun one -> one.Hp <= 4 && (one.ByName || one.ByLook)) ] do
    let hits = arrive |> List.filter test
    let by = hits |> List.countBy _.Difficulty |> List.sort |> List.map (fun (d, n) -> $"{d} {n}") |> String.concat ", "
    line $"  {label}: {hits.Length} ({by}); in {hits |> List.map _.Story |> List.distinct |> List.length} stories"

/// The number that the look, the concept or the page gives the group, if it gives one.
let said (one: Arrival) =
    let found = Regex.Match(one.Look + " " + one.Text, @"\b(pair|two|three|trio|four|five|six|dozen|several)\b(?= (?:of )?(?:[\w-]+,? ){0,4}[a-z]+(?:s|men|people|wolves)\b)", RegexOptions.IgnoreCase)
    if found.Success then found.Value.ToLowerInvariant() else "no number"

let listed pairs = pairs |> List.sortByDescending snd |> List.map (fun (what, times) -> $"{what} {times}") |> String.concat ", "

let marked = arrive |> List.filter (fun one -> (one.ByName || one.ByLook || one.ByPage) && one.Alike = 1)
line $"\nOne made for a group, the number told: {marked |> List.countBy said |> listed}"
line $"  their blocks: {marked |> List.countBy _.Block |> listed}"
let more = arrive |> List.filter (fun one -> one.How = "made") |> List.countBy (fun one -> one.Alike) |> List.sort
line $"New foes made, by how many of their block came on that page: {more}"

line "\nFights by difficulty: how many foes they begin with"
for difficulty, own in fights |> List.groupBy _.Difficulty |> List.sortBy fst do
    let sizes = own |> List.countBy (fun fight -> min 6 fight.Foes.Length) |> List.sort |> List.map (fun (n, c) -> $"{n}: {c}") |> String.concat "  "
    let share = own |> List.map (fun fight -> 100 * fight.Xp / max 1 fight.Budget) |> List.sort
    let one = own |> List.filter (fun fight -> fight.Foes.Length = 1)
    line $"  {difficulty}: {own.Length} fights | {sizes} | more joined later in {own |> List.filter (fun fight -> fight.Later > 0) |> List.length} | median {share[share.Length / 2]}%% of the budget | one foe though the page or its look tells of several {one |> List.filter _.Group |> List.length} of {one.Length} | heroes {own |> List.countBy _.Heroes |> List.sort} | level {own |> List.countBy _.Level |> List.sort}"

line "\nHow fights ended, by heroes and foes at the start"
for (heroes, foes), own in fights |> List.groupBy (fun fight -> fight.Heroes, fight.Foes.Length) |> List.sortBy fst do
    let ends = own |> List.countBy _.Ended |> List.sortByDescending snd |> List.map (fun (ending, times) -> $"{ending} {times}") |> String.concat ", "
    line $"  {heroes} heroes, {foes} foes: {own.Length} fights: {ends}"

line "\nWhat stands for a group (name | block | hp | difficulty | how | N name, L look, P page | alike | story page)"
for one in arrive |> List.filter (fun one -> one.ByName || one.ByLook || one.ByPage) do
    let marks = (if one.ByName then "N" else "") + (if one.ByLook then "L" else "") + (if one.ByPage then "P" else "")
    line $"{one.Name} | {one.Block} | {one.Hp} | {one.Difficulty} | {one.How} | {marks} | {one.Alike} | {one.Story} p{one.Page} | {one.Text.Replace('\n', ' ')[.. min 330 (one.Text.Length - 1)]}"
line "\nNot marked, every ninth"
for index, one in arrive |> List.filter (fun one -> not (one.ByName || one.ByLook || one.ByPage)) |> List.indexed do
    if index % sampled = 0 then line $"{one.Name} | {one.Block} | {one.Alike} | {one.Story} p{one.Page} | {one.Text.Replace('\n', ' ')}"
line "\nBlocks of one-foe fights"
for (block: string list), n in fights |> List.filter (fun fight -> fight.Foes.Length = 1) |> List.countBy _.Foes |> List.sortByDescending snd |> List.truncate 25 do line $"  {block} {n}"
say.Close()
