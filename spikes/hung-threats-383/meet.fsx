// #383: a paper replay of the proposal, no model: each creature of the plan stands, from its act's start, at the place of its
// event. Does the party stand there, and on which page would a won roll of a look (or a blow at nobody) there meet it? Build
// first. dotnet fsi meet.fsx <first run stamp> <least pages> [part of the run's name to list]
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core

let first, least = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2]
let shown = fsi.CommandLineArgs |> Array.tryItem 3 |> Option.defaultValue "-"
let looks = set [ Perception; Investigation; Survival; Nature; Arcana; Insight; Stealth ]

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.sort
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, first) >= 0)
    |> Array.toList
    |> List.collect (fun run ->
        match (try RPGGen.Eval.StoryJudge.readStories run with _ -> Error "unreadable") with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName run, story)
        | Error _ -> [])
    |> List.filter (fun (_, story) -> story.Pages.Length >= least)

type Meeting = { Name: string; Placed: bool; There: int list; Tried: int list; Won: int list; Made: int option; What: string }

let found =
    [ for run, story in stories do
          let turns = Saved.turns (run, story) |> List.ofSeq
          let names =
              turns
              |> List.collect (fun turn -> turn.After.Arc |> Option.map (fun arc -> arc.Cast |> List.filter _.Kind.IsCastCreature |> List.map _.Key) |> Option.defaultValue [])
              |> List.distinct

          for key in names do
              // On each page: the entry is in the plan, unmade, and an event of the act in play that needs it waits where the party stands.
              let there =
                  turns
                  |> List.filter (fun turn ->
                      match turn.Before.Arc with
                      | Some arc ->
                          turn.Before.Combat.IsNone
                          && arc.Cast |> List.exists (fun entry -> entry.Key = key && entry.Bound.IsNone)
                          // Play's own test of an event that may come here now.
                          && StoryArc.atParty turn.Before |> List.exists (fun beat -> List.contains key beat.Needs)
                      | None -> false)
              let last = (List.last turns).After.Arc.Value
              let entry = last.Cast |> List.find (fun entry -> entry.Key = key)
              let isLook roll = match roll with Checked(_, SkillCheck skill, _, _, _) -> looks.Contains skill | _ -> false
              let isWon roll = match roll with Checked(_, SkillCheck skill, _, _, true) -> looks.Contains skill | Refused(_, why) -> why.Contains "target" || why.Contains "not here" | _ -> false
              run, story,
              { Name = entry.Name
                Placed = last.Beats |> List.exists (fun beat -> List.contains key beat.Needs && (StoryArc.placeOf last beat).IsSome)
                There = there |> List.map _.Page.Number
                Tried = there |> List.filter (fun turn -> turn.Page.Rolls |> List.exists isLook) |> List.map _.Page.Number
                Won = there |> List.filter (fun turn -> turn.Page.Round.IsNone && turn.Page.Rolls |> List.exists isWon) |> List.map _.Page.Number
                Made = entry.Bound |> Option.map snd
                What =
                  last.Beats
                  |> List.filter (fun beat -> List.contains key beat.Needs && (StoryArc.placeOf last beat).IsSome)
                  |> List.map _.What
                  |> String.concat " // " } ]

let all = found |> List.map (fun (_, _, one) -> one)
let count test = all |> List.filter test |> List.length
printfn "stories %d, creatures %d" stories.Length all.Length
printfn "its event has a place %d | the party stands there while it is unmade %d | tries a look there %d | wins one (or strikes at nobody) %d" (count _.Placed) (count (fun one -> not one.There.IsEmpty)) (count (fun one -> not one.Tried.IsEmpty)) (count (fun one -> not one.Won.IsEmpty))
let perStory = found |> List.groupBy (fun (run, story, _) -> run, story.Scenario, story.Seed) |> List.map (fun (_, these) -> these |> List.filter (fun (_, _, one) -> not one.Won.IsEmpty) |> List.length)
printfn "meetings a story: %A" (perStory |> List.countBy id |> List.sort)
for run, story, one in found do
    if run.Contains shown || not one.Won.IsEmpty then
        let pages (these: int list) = these |> List.map string |> String.concat " "
        let what = if one.Won.IsEmpty then "" else one.What
        printfn "%s %s s%d | %s | placed %b there [%s] | won look [%s] | made %A | %s" run story.Scenario story.Seed one.Name one.Placed (pages one.There) (pages one.Won) one.Made what
