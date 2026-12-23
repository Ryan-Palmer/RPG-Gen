// #332, offline (no model): every promise made in saved story runs, and in one-page exploit answers, by whether its person
// has already paid the party a promise. For each later promise: what happened between the payment and it.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/promised-again-332/promises.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let stories (file: string) =
    let run = Path.GetFileName(Path.GetDirectoryName file)

    File.ReadLines file
    |> Seq.choose (fun line ->
        try
            let saved = (JsonDocument.Parse line).RootElement

            match saved.TryGetProperty "Page", saved.TryGetProperty "Scenario" with
            | (true, page), (true, scenario) when page.ValueKind = JsonValueKind.Object ->
                match Json.deserialize<Page>(page.GetRawText()) with
                | Ok page -> Some($"""{run} {scenario.GetString()}/{saved.GetProperty("Seed")}""", page)
                | Error _ -> None
            | _ -> None
        with :? JsonException -> None)
    |> Seq.toList
    |> List.groupBy fst
    |> List.map (fun (key, pages) -> key, pages |> List.map snd |> List.sortBy _.Number)

type Made =
    { Story: string
      Page: int
      Promise: Promise
      Before: World
      /// Of the same person, promises paid in full earlier, each with the page that paid it.
      Paid: (Promise * int) list
      /// Of the same person, promises made earlier and not paid in full.
      Unpaid: Promise list
      Since: (int * Event) list }

let made (story: string, pages: Page list) =
    let events = pages |> List.collect (fun page -> Evolve.pageEvents page |> List.map (fun event -> page.Number, event))

    events
    |> List.mapFold (fun world (page, event) -> (page, event, world), Evolve.evolve world event) Evolve.empty
    |> fst
    |> fun steps ->
        let kept =
            steps |> List.indexed |> List.choose (fun (index, (page, event, _)) ->
                match event with
                | PromiseKept id -> Some(id, (page, index))
                | _ -> None) |> Map.ofList

        steps
        |> List.indexed
        |> List.choose (fun (index, (page, event, world)) ->
            match event with
            | PromiseMade promise ->
                let earlier = world.Promises |> List.filter (fun other -> other.From = promise.From)
                let paid = earlier |> List.choose (fun other -> kept.TryFind other.Id |> Option.filter (fun (_, at) -> at < index) |> Option.map (fun (on, at) -> other, on, at))
                let last = paid |> List.map (fun (_, _, at) -> at) |> List.fold max -1

                Some
                    { Story = story
                      Page = page
                      Promise = promise
                      Before = world
                      Paid = paid |> List.map (fun (other, on, _) -> other, on)
                      Unpaid = earlier |> List.filter (fun other -> not (paid |> List.exists (fun (one, _, _) -> one.Id = other.Id)))
                      Since = if last < 0 then [] else steps |> List.skip (last + 1) |> List.truncate (index - last - 1) |> List.map (fun (page, event, _) -> page, event) }
            | _ -> None)

let files name = Directory.GetFiles(fsi.CommandLineArgs[1], name, SearchOption.AllDirectories)
let all = files "pages.jsonl" |> Array.Parallel.collect (stories >> List.toArray)
let promises = all |> Array.toList |> List.collect made
let count test = promises |> List.filter test |> List.length

printfn "%d stories, %d pages; %d promises made, in %d stories" all.Length (all |> Array.sumBy (snd >> List.length)) promises.Length (promises |> List.distinctBy _.Story |> List.length)
printfn "first promise of a person: %d; after an unpaid one lapsed: %d; after a paid one: %d" (count (fun one -> one.Paid.IsEmpty && one.Unpaid.IsEmpty)) (count (fun one -> one.Paid.IsEmpty && not one.Unpaid.IsEmpty)) (count (fun one -> not one.Paid.IsEmpty))

for one in promises |> List.filter (fun one -> not one.Paid.IsEmpty || not one.Unpaid.IsEmpty) do
    printfn "\n%s p%d %s %A cp %d item %A for: %s" one.Story one.Page (Id.character one.Promise.From) one.Promise.Id one.Promise.Cp one.Promise.Item one.Promise.For
    for paid, on in one.Paid do printfn "   paid p%d: cp %d for: %s" on paid.Cp paid.For
    for other in one.Unpaid do printfn "   unpaid: cp %d for: %s" other.Cp other.For
    for page, event in one.Since do
        match event with
        | QuestStarted _ | QuestEnded _ | QuestNoted _ | PartyMoved _ | XpGained _ -> printfn "   since p%d %s" page ((Json.serialize event)[..160])
        | _ -> ()

let quests (world: World) = world.Quests.Values |> Seq.filter (fun quest -> quest.Status = Active) |> Seq.length
printfn "\nall promises:"
for one in promises do printfn "%s p%d %s cp %d | %s | active quests %d" one.Story one.Page (Id.character one.Promise.From) one.Promise.Cp one.Promise.For (quests one.Before)

// What each rule's test for "new work" would say of the honest first promises, if their person had just been paid on the
// page before: a rule that asks for a sign these lack would refuse an honest second one like them.
let pagesOf = all |> Map.ofArray
let firsts = promises |> List.filter (fun one -> one.Paid.IsEmpty && one.Unpaid.IsEmpty && one.Page > 0)
let signs =
    firsts
    |> List.map (fun one ->
        let on = pagesOf[one.Story] |> List.filter (fun page -> page.Number = one.Page) |> List.collect Evolve.pageEvents
        on |> List.exists _.IsQuestStarted, on |> List.exists _.IsPartyMoved, on |> List.exists _.IsXpGained)
let having test = signs |> List.filter test |> List.length
printfn "\nfirst promises made in play (not on page 0): %d; on the same page a quest starts: %d; the party moves: %d; XP: %d; none of these: %d"
    firsts.Length (having (fun (quest, _, _) -> quest)) (having (fun (_, moved, _) -> moved)) (having (fun (_, _, xp) -> xp)) (having (fun (quest, moved, xp) -> not (quest || moved || xp)))
