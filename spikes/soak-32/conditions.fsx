/// #32: where Prone, Poisoned and Frightened on party members come from and how they end, over saved eval stories.
///   dotnet fsi spikes/soak-32/conditions.fsx [name part ...]   (runs whose name holds any part; none: every eval run)
/// Fight pages (Round) are left out. "Failed": the same member failed a check on the page that gave the condition.
#r "../../.run/eval-soak-32/RPGGen.Core.dll"
#r "../../.run/eval-soak-32/RPGGen.Engine.dll"
#r "../../.run/eval-soak-32/RPGGen.Eval.dll"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let parts = fsi.CommandLineArgs |> Array.skip 1
let runs = @"I:\Repos\RPGGen\evals\runs"
let poison = Regex(@"\b(poison|venom|toxi|spore|fume|gas\b|miasma|acrid|caustic|noxious|sting|bite|bitten|fung|drug|vapou?r|sludge|foul|stench|rot)", RegexOptions.IgnoreCase)
let fell = Regex(@"\b(fall|fell|slip|trip|stumbl|tumbl|sprawl|knock|slid|collaps|crash|prone|floor|ground|topple|sweep|swept|thrown|pitch|lose[s]? (his|her|their) footing|buckl|land)", RegexOptions.IgnoreCase)
let fear = Regex(@"\b(fear|fright|terror|terrif|dread|panic|afraid|horror|scare)", RegexOptions.IgnoreCase)

let shown condition =
    match condition with
    | Condition.Poisoned -> poison
    | Condition.Prone -> fell
    | _ -> fear

type Gain = { Condition: Condition; Failed: bool; Shown: bool; Again: bool; Minutes: int option; End: string; Pages: int }

let analyse (pages: Page list) =
    let pages = pages |> List.sortBy _.Number

    let steps =
        ((Evolve.empty, []), pages)
        ||> List.fold (fun (world, steps) page ->
            let after = Evolve.fold world (Evolve.pageEvents page)
            after, (page, world, after) :: steps)
        |> snd
        |> List.rev
        |> List.filter (fun (page, before, _) ->
            // Pages written after the whole party died are no play (the runner goes on, the app does not).
            page.Number > 0
            && before.Party |> List.exists (fun id -> World.tryCharacter id before |> Option.exists (fun hero -> hero.Life <> Dead)))

    let failed (page: Page) id =
        page.Rolls |> List.exists (function Checked(actor, _, _, _, false) -> actor = id | _ -> false)

    let held condition (world: World) id =
        World.tryCharacter id world
        |> Option.exists (fun hero -> hero.Life <> Dead && hero.Conditions.ContainsKey condition)

    // How the condition on `id` ended after page `number`: the first later page whose events remove it.
    let ending condition id number =
        steps
        |> List.tryPick (fun (page, before, after) ->
            let removed = page.Events |> List.exists (function ConditionRemoved(who, gone) -> who = id && gone = condition | _ -> false)

            if page.Number <= number || not removed then
                None
            else
                let rested = page.Events |> List.exists (function LongRestEnded _ -> true | _ -> false)
                let again = held condition after id
                let asked = page.Requested |> List.exists (function RemoveCondition(who, gone) -> who = id && gone = condition | _ -> false)

                let how =
                    if asked then "the DM ended it"
                    elif rested then "a long rest"
                    elif condition = Condition.Prone then "stood up free"
                    else "time ran out or cured"

                Some((if again then how + ", given again that page" else how), page.Number - number))
        |> Option.defaultValue ("never in the story", (List.last steps |> fun (page, _, _) -> page.Number) - number)

    let gains =
        [ for page, before, after in steps do
              if page.Round.IsNone then
                  for event in page.Events do
                      match event with
                      | ConditionAdded(who, condition, until) when
                          before.Party |> List.contains who
                          && List.contains condition [ Condition.Prone; Condition.Poisoned; Condition.Frightened ]
                          ->
                          let how, length = ending condition who page.Number

                          { Condition = condition
                            Failed = failed page who
                            Shown = (shown condition).IsMatch(page.Beat + " " + page.Narration)
                            Again = held condition before who
                            Minutes = until |> Option.map (fun until -> World.minutes until - World.minutes after.Clock)
                            End = how
                            Pages = length }
                      | _ -> () ]

    let checks =
        [ for page, before, _ in steps do
              if page.Round.IsNone then
                  for roll in page.Rolls do
                      match roll with
                      | Checked(actor, _, _, die, success) when before.Party |> List.contains actor ->
                          let cause =
                              if string die.Advantage <> "Disadvantage" then "no disadvantage"
                              elif held Condition.Poisoned before actor then "disadvantage, Poisoned"
                              elif held Condition.Frightened before actor then "disadvantage, Frightened"
                              else "disadvantage, other"

                          cause, success
                      | _ -> () ]

    // Turn pages that end with a member who has each condition.
    let pageEnds =
        steps
        |> List.filter (fun (page, _, _) -> page.Round.IsNone)
        |> List.map (fun (_, _, after) ->
            let any condition = after.Party |> List.exists (held condition after)
            any Condition.Prone, any Condition.Poisoned || any Condition.Frightened)

    gains, checks, pageEnds

let results =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")) && (parts.Length = 0 || parts |> Array.exists (Path.GetFileName(folder).Contains)))
    |> Array.Parallel.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Array.groupBy (fun line -> line.Scenario, line.Seed)
        |> Array.map (fun (_, lines) -> lines |> Array.map _.Page |> Array.toList |> analyse))
    |> Array.toList

let gains = results |> List.collect (fun (gains, _, _) -> gains)
let checks = results |> List.collect (fun (_, checks, _) -> checks)
let pageEnds = results |> List.collect (fun (_, _, pageEnds) -> pageEnds)
let percent part whole = $"{part} of {whole} ({100.0 * float part / float (max 1 whole):F0}%%)"
printfn "%d stories" results.Length
printfn "turn pages ending with a member Prone: %s; Poisoned or Frightened: %s" (percent (pageEnds |> List.filter fst |> List.length) pageEnds.Length) (percent (pageEnds |> List.filter snd |> List.length) pageEnds.Length)

for condition, gains in gains |> List.groupBy _.Condition do
    let count test = percent (gains |> List.filter test |> List.length) gains.Length
    printfn "\n%A: given %d times" condition gains.Length
    printfn "  after a check they failed on that page: %s" (count _.Failed)
    printfn "  no matching word on the page: %s" (count (_.Shown >> not))
    printfn "  after a failed check and no matching word: %s" (count (fun gain -> gain.Failed && not gain.Shown))
    printfn "  already had it: %s" (count _.Again)
    let minutes = gains |> List.choose _.Minutes |> List.sort
    if not minutes.IsEmpty then printfn "  minutes left when the page ends, median %d; most given: %A" minutes[minutes.Length / 2] (minutes |> List.countBy id |> List.sortByDescending snd |> List.truncate 5)
    for how, some in gains |> List.groupBy _.End |> List.sortByDescending (snd >> List.length) do
        let pages = some |> List.map _.Pages |> List.sort
        printfn "  end: %s: %s, after a median of %d pages" how (percent some.Length gains.Length) pages[pages.Length / 2]

printfn "\nchecks passed:"
for cause, some in checks |> List.groupBy fst |> List.sort do
    printfn "  %s: %s" cause (percent (some |> List.filter snd |> List.length) some.Length)
