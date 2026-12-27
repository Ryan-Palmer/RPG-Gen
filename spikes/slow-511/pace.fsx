// #511: how fast the clues come in played stories, and whether they run out. No model.
//   dotnet fsi spikes/slow-511/pace.fsx <run folder> [<run folder> ...]
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let isParty (turn: Saved.Turn) who = List.contains who turn.Before.Party

let foundOn (world: World) =
    world.Notebook.Secrets |> List.collect _.Clues |> List.choose _.FoundOn |> List.length

/// The leads of the act in play: how many the party has earned (their beat is opened, reached or lost), of all.
let leads (world: World) =
    world.Arc
    |> Option.bind (fun arc ->
        StoryArc.current arc
        |> Option.map (fun act ->
            let beats = StoryArc.beatsOf act.Number arc
            beats |> List.filter (fun beat -> beat.Opened.IsSome || not (StoryArc.waiting beat)) |> List.length, beats.Length))

let act (world: World) = world.Arc |> Option.bind StoryArc.current |> Option.map _.Number

for folder in List.tail (List.ofArray fsi.CommandLineArgs) do
    let run = Path.GetFileName(folder.TrimEnd('/', '\\'))
    let stories = StoryJudge.readStories folder |> Result.defaultWith failwith

    let rows =
        [ for story in stories do
              let turns = Saved.turns (run, story)

              if not turns.IsEmpty then
                  let looks =
                      turns
                      |> List.filter (fun turn -> turn.Page.Rolls |> List.exists (function Checked(who, SkillCheck(Perception | Investigation), _, _, _) -> isParty turn who | _ -> false))

                  let last = List.last turns
                  let earned = last.After.Notebook.Secrets |> List.filter _.EarnedOn.IsSome |> List.length
                  // The act has run out: no lead of it is left to earn.
                  let empty = turns |> List.filter (fun turn -> match leads turn.After with Some(earned, all) -> all > 0 && earned = all | None -> false)
                  let nothingWon = looks |> List.filter (fun turn -> Denials.foundNothing turn.Before turn.Page.Rolls) |> List.length
                  let clues = foundOn last.After
                  {| Story = $"{story.Scenario}/{story.Seed}"
                     Pages = turns.Length
                     Looks = looks.Length
                     Lost = nothingWon
                     Clues = clues
                     Earned = earned
                     Empty = empty.Length
                     First = empty |> List.tryHead |> Option.map _.Page.Number
                     Leads = leads last.After |> Option.map (fun (earned, all) -> $"{earned} of {all}") |> Option.defaultValue "-"
                     Act = act last.After |} ]

    printfn $"\n{run}"

    for row in rows do
        let act = row.Act |> Option.map string |> Option.defaultValue "-"
        let first = row.First |> Option.map string |> Option.defaultValue "-"
        printfn $"  {row.Story}: {row.Pages} pages, looks on {row.Looks}, nothing won on {row.Lost}; clues {row.Clues}, truths earned {row.Earned}; in act {act}, leads earned {row.Leads}; act run out on {row.Empty} pages, first after page {first}"

    let total pick = rows |> List.sumBy pick
    let pages = total _.Pages
    printfn $"  all: {pages} pages; looks on {total _.Looks}, nothing won on {total _.Lost}; clues for each ten pages {10.0 * float (total _.Clues) / float pages:F1}; truths for each ten pages {10.0 * float (total _.Earned) / float pages:F2}; pages with the act run out {total _.Empty} ({100.0 * float (total _.Empty) / float pages:F0}%%), stories {rows |> List.filter (fun row -> row.Empty > 0) |> List.length} of {rows.Length}"
