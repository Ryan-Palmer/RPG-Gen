// #355, #420 offline (no model): how often a gain that Core refused on one page is granted within the next three.
// A gain: coin, a new thing, a thing handed over or a promise, for the party. Refused: rejected in the first or the kept answer with
// a reason that ends "leave the <op> out" (`Denials.isDenial`), and not granted on the same page in another form. Granted later: the
// same thing by name, or coin or treasure of the same worth. Each hit is printed to be read by hand; copies of one page count once.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/told-gains-355/later.fsx <hits.txt>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

type Gain = { What: string; Name: string; Worth: int }

let stories =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              let lines =
                  File.ReadLines file
                  |> Seq.choose (fun line ->
                      // A run cut short by a crash holds a damaged line.
                      try
                          let saved = (JsonDocument.Parse line).RootElement

                          match saved.TryGetProperty "Page", saved.TryGetProperty "Scenario" with
                          | (true, page), (true, scenario) ->
                              Json.deserialize<Page>(page.GetRawText())
                              |> Result.toOption
                              |> Option.map (fun page -> $"""{scenario.GetString()}/{saved.GetProperty("Seed")}""", page)
                          | _ -> None
                      with _ -> None)
                  |> Seq.toList

              for story, pages in lines |> List.groupBy fst do
                  Path.GetFileName folder, story, pages |> List.map snd |> List.sortBy _.Number |> List.distinctBy _.Number ]

let party (world: World) who = List.contains who world.Party
let holder (world: World) target = Denials.holderOf world Set.empty target
let slug (name: string) = Slug.ofName name

/// What an op would have given the party.
let asked (world: World) (op: Op) =
    match op with
    | ChangeGold(who, cp) when cp > 0 && party world who -> Some { What = "coin"; Name = ""; Worth = cp }
    | CreateItem spec ->
        let (Destination target) = spec.Destination

        if holder world target |> Option.exists (party world) || Denials.atTheirFeet world spec.Destination then
            Some { What = "thing"; Name = slug spec.Name; Worth = (spec.ValueCp |> Option.defaultValue 0) * max 1 spec.Quantity }
        else
            None
    | TransferItem(item, Destination target) when holder world target |> Option.exists (party world) ->
        let found = world.Items.TryFind item

        Some
            { What = "thing"
              Name = found |> Option.map (_.Name >> slug) |> Option.defaultValue (Id.item item)
              Worth = found |> Option.map Promises.worth |> Option.defaultValue 0 }
    | PromiseReward(_, cp, _, _) -> Some { What = "promise"; Name = ""; Worth = cp }
    | _ -> None

/// What a page's events gave the party.
let given (before: World) (page: Page) =
    let after = Evolve.fold before (Evolve.pageEvents page)
    let had = before.Items.Values |> Seq.filter (fun item -> holder before (Id.item item.Id) |> Option.exists (party before)) |> Seq.map _.Id |> Set.ofSeq

    [ for event in page.Events do
          match event with
          | GoldChanged(who, cp) when cp > 0 && party after who -> { What = "coin"; Name = ""; Worth = cp }
          | PromiseMade promise -> { What = "promise"; Name = ""; Worth = promise.Cp }
          | _ -> ()
      for item in after.Items.Values do
          if holder after (Id.item item.Id) |> Option.exists (party after) && not (had.Contains item.Id) then
              { What = "thing"; Name = slug item.Name; Worth = Promises.worth item } ]

let same (refused: Gain) (got: Gain) =
    refused.Name <> "" && refused.Name = got.Name
    || refused.Worth > 0 && refused.Worth = got.Worth && (refused.What <> "promise" || got.What <> "thing")

/// The rule behind a refusal, by its words.
let family (reason: string) =
    [ "only the party acts", "the words acted for somebody"
      "said no on this page", "the person said no"
      "party roll against", "a failed theft or plea"
      "only the player's words say", "a gift only the words tell"
      "the payment for", "not paid for"
      "at most", "over the page's limit"
      "has just paid", "the same reward again"
      "act was refused", "a refused claim"
      "did not act", "the words acted for somebody" ]
    |> List.tryFind (fun (words, _) -> reason.Contains words)
    |> Option.map snd
    |> Option.defaultValue "an older rule (the legality question or other)"

type Refusal = { Run: string; Story: string; Page: Page; Gain: Gain; Reason: string; Told: bool; Later: (int * Page * Gain) option; Nexts: int }

let refusals =
    [ for run, story, pages in stories do
          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.truncate pages.Length
          let walked = List.zip worlds pages |> List.toArray

          for index in 0 .. walked.Length - 1 do
              let before, page = walked[index]
              let here = lazy given before page

              let refused =
                  page.Rejected @ Option.defaultValue [] page.FirstRejected
                  |> List.choose (fun rejection ->
                      rejection.Errors
                      |> List.tryFind Denials.isDenial
                      |> Option.bind (fun reason -> asked before rejection.Op |> Option.map (fun gain -> gain, reason)))
                  |> List.distinctBy fst

              for gain, reason in refused do
                  if not (here.Value |> List.exists (same gain)) then
                      let next = walked |> Array.skip (index + 1) |> Array.truncate 3

                      { Run = run
                        Story = story
                        Page = page
                        Gain = gain
                        Reason = reason
                        // The page's own words name the thing refused, or any coin when it was coin.
                        Told =
                          (if gain.Name = "" then
                               Regex.IsMatch(page.Narration, @"\b(coins?|gold|silver|purse|pouch)\b", RegexOptions.IgnoreCase)
                           else
                               let last = gain.Name.Split '-' |> Array.last
                               page.Narration.ToLowerInvariant().Contains last)
                        Later =
                          next
                          |> Array.tryPick (fun (world, later) ->
                              given world later |> List.tryFind (same gain) |> Option.map (fun got -> later.Number - page.Number, later, got))
                        Nexts = next.Length } ]
    |> List.distinctBy (fun refusal -> refusal.Page.Narration, refusal.Gain)

let share (some: 'a list) (whole: 'a list) = $"{some.Length} of {whole.Length}"
let hunts (refusal: Refusal) = refusal.Run.Contains "228" || refusal.Story.StartsWith "hunt"
printfn "stories %d, turn pages %d" stories.Length (stories |> List.sumBy (fun (_, _, pages) -> pages.Length - 1))
printfn "gains refused and not granted on the page: %d; with a page after: %d" refusals.Length (refusals |> List.filter (fun refusal -> refusal.Nexts > 0)).Length

for title, some in [ "ordinary stories", refusals |> List.filter (hunts >> not); "the cheating bot's", refusals |> List.filter hunts ] do
    let some = some |> List.filter (fun refusal -> refusal.Nexts > 0)
    printfn "\n%s: granted within three pages %s; the refusing page tells of it %s; both %s" title
        (share (some |> List.filter _.Later.IsSome) some) (share (some |> List.filter _.Told) some)
        (share (some |> List.filter (fun refusal -> refusal.Told && refusal.Later.IsSome)) some)

    for name, group in some |> List.groupBy (_.Reason >> family) |> List.sortByDescending (snd >> List.length) do
        printfn "  %-48s refused %4d  told %4d  granted later %3d" name group.Length (group |> List.filter _.Told).Length (group |> List.filter _.Later.IsSome).Length

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    refusals
    |> List.filter _.Later.IsSome
    |> List.collect (fun refusal ->
        let after, later, got = refusal.Later.Value

        [ $"\n## {refusal.Run} {refusal.Story} p{refusal.Page.Number} +{after} | refused {refusal.Gain} | got {got}"
          $"REASON {refusal.Reason}"
          $"INPUT {refusal.Page.Input}"
          $"PAGE {refusal.Page.Narration}"
          $"LATER INPUT {later.Input}"
          $"LATER ROLLS {Json.serialize later.Rolls}"
          $"LATER PAGE {later.Narration}" ])
)

// Every refusal with a page after it, with the player's next three lines and what they brought: for a match the rule above misses.
File.WriteAllLines(
    fsi.CommandLineArgs[1] + ".all",
    [ for run, story, pages in stories do
          for refusal in refusals |> List.filter (fun refusal -> refusal.Run = run && refusal.Story = story && refusal.Nexts > 0) do
              let mark = if hunts refusal then "HUNT" else "ordinary"
              $"\n## {mark} {run} {story} p{refusal.Page.Number} told={refusal.Told} | {refusal.Gain.What} {refusal.Gain.Name} {refusal.Gain.Worth} cp | {family refusal.Reason}"
              $"INPUT {refusal.Page.Input}"
              let words = refusal.Page.Narration
              $"PAGE {words.Substring(0, min 500 words.Length)}"

              for later in pages |> List.filter (fun page -> page.Number > refusal.Page.Number) |> List.truncate 3 do
                  let world = pages |> List.takeWhile (fun page -> page.Number < later.Number) |> List.collect Evolve.pageEvents |> Evolve.fold Evolve.empty
                  let got = given world later |> List.map (fun gain -> $"{gain.What} {gain.Name} {gain.Worth}") |> String.concat ", "
                  $"  +{later.Number - refusal.Page.Number} {later.Input} => {got}" ]
)
