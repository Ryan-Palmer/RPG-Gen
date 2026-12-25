/// The marks for the land question (#334, docs/design/jobs-in-play.md section 4). Two readers labelled each town apart; a
/// land they differ on is not asked about.
module RPGGen.Eval.JobLands

open System.IO
open RPGGen.Core.Tables
open RPGGen.Engine

type Town =
    {
        Key: string
        Name: string
        Description: string
        /// The lands both readers see there.
        Lands: Rows.Setting list
        /// The lands only one of them sees.
        Unsure: Rows.Setting list
    }

type private File = { items: Town list }

let load (path: string) : Town list =
    File.ReadAllText path
    |> Json.deserialize<File>
    |> Result.defaultWith (fun error -> failwith $"{path}: {error}")
    |> _.items

type Outcome =
    { Key: string
      Land: Rows.Setting
      Repeat: int
      Wanted: bool
      Said: bool
      Odds: Map<string, float> option list }

/// What is asked of a town.
let asked (town: Town) = LandPrompts.lands |> List.filter (fun land -> not (List.contains land town.Unsure))

let problems (towns: Town list) =
    [ for key, uses in towns |> List.countBy _.Key do
          if uses > 1 then
              $"{key}: used twice"
      for town in towns do
          for land in town.Unsure do
              if List.contains land town.Lands then
                  $"{town.Key}: %A{land} is both sure and unsure" ]

/// The share of the lands not there that may get a yes, over all repeats.
let private wrongShare = 0.05

let marks (outcomes: Outcome list) : JobSets.Mark list =
    let absent = outcomes |> List.filter (_.Wanted >> not)
    let wrong = absent |> List.filter _.Said

    let landed =
        outcomes
        |> List.groupBy (fun outcome -> outcome.Key, outcome.Repeat)
        // A town that shows no land gets the jobs that fit anywhere.
        |> List.filter (snd >> List.exists _.Wanted)

    let without =
        landed |> List.filter (snd >> List.exists (fun answer -> answer.Wanted && answer.Said) >> not)

    [ { Name = "L1 lands not there that get a yes, at most 1 in 20"
        Passed = not absent.IsEmpty && float wrong.Length <= wrongShare * float absent.Length
        Found = $"{wrong.Length}/{absent.Length}" }
      { Name = "L2 every town that shows a land gets one of its own, every time"
        Passed = not landed.IsEmpty && without.IsEmpty
        Found = $"{landed.Length - without.Length}/{landed.Length}" } ]
