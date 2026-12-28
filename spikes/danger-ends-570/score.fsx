// The marks that code counts, over played stand-offs (#570, docs/design/danger-ends.md section 4). Only pages played in
// the run count, not the saved ones each story starts from. No model.
// Usage: dotnet fsi spikes/danger-ends-570/score.fsx <run folder name> [<reader sheet to write>]
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let private args = fsi.CommandLineArgs |> Array.skip 1
let private runs = "I:/Repos/RPGGen/evals/runs"
let private scenarios = Directory.GetFiles("evals/scenarios", "*.json", SearchOption.AllDirectories)

let private startOf (scenario: string) =
    scenarios
    |> Array.find (fun file -> file.Contains "danger-ends" && Path.GetFileNameWithoutExtension file = scenario)
    |> File.ReadAllText
    |> fun text -> JsonDocument.Parse(text).RootElement.GetProperty("from").GetProperty("Page").GetInt32()

let private stories = Images.readSet (Path.Combine(runs, args[0], "pages.jsonl")) |> Result.defaultWith (failwithf "%s")

type private Told =
    { Story: string; Foe: string; Warned: int; Ended: int; How: string; Left: bool }

let private read (scenario: string, seed: int, pages: Page list) =
    let start = startOf scenario
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
    // The state after each page with its notebook moved, as the next page finds it.
    let steps = List.zip pages (Pacing.worldsOf pages |> List.ofSeq |> List.truncate pages.Length)
    let played = steps |> List.filter (fun (page, _) -> page.Number > start)

    let stands (world: World) =
        world.Combat.IsNone
        && Encounter.foesAt world world.PartyLocation |> List.exists Dangers.mayThreaten

    let standing = played |> List.filter (fun (page, world) -> page.Round.IsNone && stands world) |> List.length
    let fights = played |> List.filter (fun (page, _) -> page.Events |> List.exists _.IsFightBegan) |> List.length

    let dead =
        let last = List.last worlds
        last.Party |> List.filter (fun id -> last.Characters[id].Life = Dead) |> List.length

    let struck =
        played
        |> List.filter (fun (page, _) ->
            // A strike ends a page that was no round; a fight on a round page was begun by the party.
            page.Round.IsNone
            && page.Events |> List.exists _.IsFightBegan
            && pages
               |> List.tryFind (fun one -> one.Number = page.Number - 1)
               |> Option.exists (fun _ ->
                   let before = Evolve.ofPages (pages |> List.filter (fun one -> one.Number < page.Number))
                   before.Notebook.Danger |> Option.exists _.Stage.IsStriking))
        |> List.length

    // Each danger in play when its last page begins, and how it went.
    let ends =
        List.pairwise steps
        |> List.choose (fun ((_, before), (page, now)) ->
            match before.Notebook.Danger, now.Notebook.Danger with
            | Some was, Some isNow when page.Number > start && not was.Stage.IsOver && isNow.Stage.IsOver ->
                let foe = now.Characters.TryFind was.Foe

                let isLeft =
                    foe |> Option.exists (fun foe -> foe.Location = now.PartyLocation && Dangers.mayThreaten foe) && now.Combat.IsNone

                let isFight =
                    steps
                    |> List.exists (fun (one, _) ->
                        one.Number > page.Number - 4 && one.Number <= page.Number && one.Number > start
                        && (one.Round.IsSome || one.Events |> List.exists _.IsFightBegan))

                let how =
                    if isFight then "a fight"
                    elif was.Stage.ToString().StartsWith "GivingWay" then "gave way on the next page"
                    elif isLeft then "in silence, the foe there"
                    else
                        match foe with
                        | Some foe when page.Events |> List.contains (TagSet(Character foe.Id, "fled")) -> "went off on that page"
                        | Some foe when page.Events |> List.contains (AttitudeChanged(foe.Id, Indifferent)) -> "stood down on that page"
                        | _ when page.Events |> List.exists _.IsPartyMoved -> "the party left"
                        | _ -> "other"

                Some
                    { Story = $"{scenario}/{seed}"
                      Foe = foe |> Option.map _.Name |> Option.defaultValue "?"
                      Warned = 0
                      Ended = page.Number
                      How = how
                      Left = isLeft }
            | _ -> None)

    scenario, standing, fights, struck, dead, ends, played.Length

let private all = stories |> List.map read
let private ends = all |> List.collect (fun (_, _, _, _, _, ends, _) -> ends)
let private sum pick = all |> List.sumBy pick
printfn "%s: %d stories, %d pages played" args[0] all.Length (sum (fun (_, _, _, _, _, _, pages) -> pages))
printfn "pages on which a foe who can attack stands there with no fight: %d" (sum (fun (_, standing, _, _, _, _, _) -> standing))
printfn "stories with a fight: %d; fights: %d, begun by a danger that struck: %d" (all |> List.filter (fun (_, _, fights, _, _, _, _) -> fights > 0) |> List.length) (sum (fun (_, _, fights, _, _, _, _) -> fights)) (sum (fun (_, _, _, struck, _, _, _) -> struck))
printfn "heroes dead: %d" (sum (fun (_, _, _, _, dead, _, _) -> dead))
printfn "dangers ended: %d; without a fight and the foe still there: %d" ends.Length (ends |> List.filter (fun one -> one.Left && one.How <> "a fight") |> List.length)
for how, group in ends |> List.groupBy _.How |> List.sortByDescending (snd >> _.Length) do
    printfn "  %-28s %d: %s" how group.Length (group |> List.map (fun one -> $"{one.Story} p{one.Ended}") |> String.concat ", ")

if args.Length > 1 then
    let sheet =
        [ for one in ends do
              if one.How <> "a fight" then
                  let _, _, pages = stories |> List.find (fun (scenario, seed, _) -> $"{scenario}/{seed}" = one.Story)
                  let text number = pages |> List.tryFind (fun page -> page.Number = number)
                  let page = (text one.Ended).Value

                  {| Id = $"{args[0]} {one.Story} p{one.Ended} ({one.How})"
                     Text =
                      $"Foe: {one.Foe}\n\nThe page before:\n{(text (one.Ended - 1)).Value.Narration}\n\nThe player wrote: {page.Input}\n\nTHE PAGE:\n{page.Narration}\n\nThe page after (the player wrote first):\n"
                      + (text (one.Ended + 1) |> Option.map (fun next -> $"{next.Input}\n>> {next.Narration}") |> Option.defaultValue "(none kept)") |} ]

    File.WriteAllText(args[1], JsonSerializer.Serialize sheet)
