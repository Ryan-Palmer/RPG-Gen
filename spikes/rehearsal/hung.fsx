// The rehearsal: pages where a danger hangs, estimated by code from the saved stories. No model, no reader.
//   dotnet fsi spikes/rehearsal/hung.fsx fit                    tries the settings against the readers' pages of the stories of 25 December
//   dotnet fsi spikes/rehearsal/hung.fsx test                   the setting frozen below against the readers' pages of play-28 and play-28b
//   dotnet fsi spikes/rehearsal/hung.fsx count <run folder>...  the estimate for each story, and how many of its pages have nobody in the log
// The readers' figure is of pages that two of three call a stand-off. This is another measure: compare it only with itself.
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core

let runs = "I:/Repos/RPGGen/evals/runs"
let readings = Path.Combine(__SOURCE_DIRECTORY__, "readers")

/// What a page says when something threatens and is not met. One family is one kind of sign.
let families =
    [ "sound", @"\b(thud|thump|scrap(e|ing)|dragg|drumming|pounding|heartbeat|grinding|thrum|rumbl|sliding|skitter|clatter|growl)"
      "shape", @"\b(dark|pale|massive|huge|heavy|hulking|bloated|looming|shadowy|shifting|dim|black|silent)[ ,]+(\w+[ ,]+){0,2}(shape|mass|form|shadow|figure|silhouette|limb|thing|bulk|void)\b|\b(the creature|monster|entity|predator|lurk)"
      "armed", @"\b(enforcer|toll-keeper|watchm[ae]n|guards?|lanterns?|spears?|crossbows?|thugs?|blades? (drawn|raised|levell?ed))\b" ]
    |> List.map (fun (name, pattern) -> name, Regex(pattern, RegexOptions.IgnoreCase))

type Setting = { Families: string list; Reach: int; Needed: int }

let isFight (turn: Saved.Turn) = turn.Page.Round.IsSome || turn.Before.Combat.IsSome || turn.After.Combat.IsSome

/// Pages with a sign of a family that is also on at least `Needed` of the `Reach` pages before and after it.
let hung (setting: Setting) (turns: Saved.Turn list) =
    let open' = turns |> List.filter (isFight >> not)

    setting.Families
    |> List.map (fun name ->
        let family = families |> List.find (fst >> (=) name) |> snd
        let signs = open' |> List.filter (fun turn -> family.IsMatch turn.Page.Narration) |> List.map _.Page.Number |> Set.ofList
        signs |> Set.filter (fun page -> [ page - setting.Reach .. page + setting.Reach ] |> List.filter (fun other -> other <> page && signs.Contains other) |> List.length >= setting.Needed))
    |> Set.unionMany

let turnsOf run scenario seed =
    match RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, run)) with
    | Error error -> failwith $"{run}: {error}"
    | Ok stories -> Saved.turns (run, stories |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed))

/// A reading's stories with the pages that two of three readers call a stand-off.
let labelled reading wanted =
    let folder = Path.Combine(readings, reading)

    let answers =
        [ for file in Directory.GetFiles(folder, "*.txt") do
              for line in File.ReadAllLines file do
                  if line.TrimStart('\uFEFF').StartsWith "{" then
                      let answer = JsonDocument.Parse(line.TrimStart '\uFEFF').RootElement
                      let pages = set [ for one in answer.GetProperty("Standoffs").EnumerateArray() do yield! [ one.GetProperty("From").GetInt32() .. one.GetProperty("To").GetInt32() ] ]
                      answer.GetProperty("Story").GetString(), pages ]

    [ for entry in JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "key.json"))).RootElement.EnumerateArray() do
          let run = entry.GetProperty("Run").GetString()
          if wanted run then
              let turns = turnsOf run (entry.GetProperty("Scenario").GetString()) (entry.GetProperty("Seed").GetInt32())
              let sets = answers |> List.filter (fst >> (=) (entry.GetProperty("Code").GetString())) |> List.map snd
              let read = turns |> List.map _.Page.Number |> List.filter (fun page -> sets |> List.filter _.Contains(page) |> List.length >= 2) |> Set.ofList
              run, turns, read ]

let correlation (pairs: (float * float) list) =
    let one, two = List.map fst pairs, List.map snd pairs
    let a, b = List.average one, List.average two
    let top = List.sumBy (fun (x, y) -> (x - a) * (y - b)) pairs
    top / sqrt (List.sumBy (fun x -> (x - a) ** 2.0) one * List.sumBy (fun y -> (y - b) ** 2.0) two + 1e-9)

let report setting (stories: (string * Saved.Turn list * Set<int>) list) =
    let counted = stories |> List.map (fun (_, turns, read) -> turns.Length, hung setting turns, read)
    let total pick = counted |> List.sumBy pick
    let pages, ours, theirs, both = total (fun (n, _, _) -> n), total (fun (_, c, _) -> c.Count), total (fun (_, _, r) -> r.Count), total (fun (_, c, r) -> (Set.intersect c r).Count)
    let r = counted |> List.map (fun (n, c, r) -> float c.Count / float n, float r.Count / float n) |> correlation
    let agree = pages - ours - theirs + 2 * both
    let chance = (float ours * float theirs + float (pages - ours) * float (pages - theirs)) / float pages / float pages
    let kappa = (float agree / float pages - chance) / (1.0 - chance)
    $"code %3d{ours} readers %3d{theirs} of %3d{pages}, both %3d{both}, kappa %.2f{kappa}, by story r %.2f{r}"

let settings =
    [ for names in [ [ "sound" ]; [ "shape" ]; [ "sound"; "shape" ]; [ "sound"; "shape"; "armed" ] ] do
          for reach, needed in [ 2, 1; 2, 2; 2, 3; 3, 3; 3, 4; 3, 5; 4, 5; 4, 6 ] do
              { Families = names; Reach = reach; Needed = needed } ]

/// Frozen on the 24 stories of reading 2, before any story of play-29 was opened: among the best agreements of the fit.
let frozen = { Families = [ "sound"; "shape"; "armed" ]; Reach = 3; Needed = 4 }

let lives (world: World) test =
    world.Characters.Values |> Seq.exists (fun one -> one.Life <> Dead && not (List.contains one.Id world.Party) && test one)

/// Nobody outside the party lives at the party's place after the page.
let nobodyHere (turn: Saved.Turn) = not (lives turn.After (fun one -> one.Location = turn.After.PartyLocation))

/// No living enemy anywhere in the log after the page.
let noFoe (turn: Saved.Turn) = not (lives turn.After (fun one -> one.Attitude = Hostile))

/// Signs of a family with none of it on the four pages before.
let newSigns (turns: Saved.Turn list) =
    [ for name in frozen.Families do
          let family = families |> List.find (fst >> (=) name) |> snd
          let signs = turns |> List.filter (fun turn -> not (isFight turn) && family.IsMatch turn.Page.Narration) |> List.map _.Page.Number |> Set.ofList
          for page in signs do
              if [ page - 4 .. page - 1 ] |> List.forall (signs.Contains >> not) then name, page ]

let looks = set [ Perception; Investigation; Survival ]

let looked isWanted (turn: Saved.Turn) =
    turn.Page.Rolls
    |> List.exists (function
        | Checked(who, SkillCheck skill, _, _, isWon) -> isWon = isWanted && looks.Contains skill && List.contains who turn.Before.Party
        | _ -> false)

/// The page put something new in the log: a person, a thing, a place, a way, a clue, an event of the story, a fact.
let gained (turn: Saved.Turn) =
    let clues (world: World) = world.Notebook.Secrets |> List.sumBy (fun secret -> secret.Clues |> List.filter _.FoundOn.IsSome |> List.length)
    clues turn.After > clues turn.Before
    || Evolve.pageEvents turn.Page
       |> List.exists (fun event ->
        event.IsCharacterCreated || event.IsItemCreated || event.IsLocationCreated || event.IsExitAdded || event.IsWayFound
        || event.IsBeatReached || event.IsBeatGiven || event.IsFactSet || event.IsLoreAdded || event.IsItemTransferred || event.IsQuestStarted || event.IsQuestNoted)

let count (runs: string list) =
    let rows =
        [ for run in runs do
              match RPGGen.Eval.StoryJudge.readStories run with
              | Error error -> failwith $"{run}: {error}"
              | Ok stories ->
                  for story in stories do
                      let turns = Saved.turns (Path.GetFileName run, story)
                      let pages = hung frozen turns
                      let these = turns |> List.filter (fun turn -> pages.Contains turn.Page.Number)
                      let still = turns |> List.filter (isFight >> not)
                      let of' test (list: Saved.Turn list) = list |> List.filter test |> List.length
                      let signs = newSigns turns
                      let lost = still |> List.filter (fun turn -> looked false turn && not (looked true turn))
                      let won = still |> List.filter (looked true)
                      let each name = signs |> List.filter (fst >> (=) name) |> List.length
                      let figures = [ turns.Length; pages.Count; of' nobodyHere these; of' noFoe these; signs.Length; each "sound"; each "shape"; each "armed"; lost.Length; of' (gained >> not) lost; won.Length; of' (gained >> not) won; turns.Length - still.Length ]
                      printfn "%-22s %s" $"{story.Scenario}/{story.Seed}" (figures |> List.map (sprintf "%5d") |> String.concat "")
                      figures ]

    printfn "%-22s %s   (%d stories)" "ALL" (rows |> List.transpose |> List.map (List.sum >> sprintf "%5d") |> String.concat "") rows.Length

match fsi.CommandLineArgs |> Array.skip 1 |> List.ofArray with
| [ "fit" ] ->
    let stories = labelled "reading-2" (fun _ -> true)
    for setting in settings do printfn "%-20s %d/%d  %s" (String.concat "+" setting.Families) setting.Needed setting.Reach (report setting stories)
| [ "test" ] ->
    let stories = labelled "reading-4" (fun _ -> true)
    for name in [ "play-28-"; "play-28b-" ] do
        let these = stories |> List.filter (fun (run, _, _) -> run.Contains name)
        printfn "%s %s" name (report frozen these)
        let read = these |> List.collect (fun (_, turns, read) -> turns |> List.filter (fun turn -> read.Contains turn.Page.Number))
        printfn "   the readers' pages %d: nobody at the place %d, no living enemy in the log %d" read.Length (read |> List.filter nobodyHere |> List.length) (read |> List.filter noFoe |> List.length)
    printfn "both %s" (report frozen stories)
| "count" :: folders ->
    printfn "%-22s %s" "" ([ "pages"; "hung"; "nobod"; "nofoe"; "signs"; "sound"; "shape"; "armed"; "lost"; "l-non"; "won"; "w-non"; "fight" ] |> List.map (sprintf "%5s") |> String.concat " " |> _.Replace("  ", " "))
    count folders
| _ -> printfn "fit | test | count <run folder>..."
