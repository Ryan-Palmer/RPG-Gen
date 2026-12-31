/// The marks for the question whether a player's line looks for work (#334, docs/design/jobs-in-play.md section 4i).
module RPGGen.Eval.JobWork

open System.IO
open RPGGen.Engine

/// A line that names nobody who has a job: only then does play ask.
type Line =
    { Key: string
      Party: string list
      Input: string
      Looks: bool }

type private File = { items: Line list }

let load (path: string) : Line list =
    File.ReadAllText path
    |> Json.deserialize<File>
    |> Result.defaultWith (fun error -> failwith $"{path}: {error}")
    |> _.items

/// The two sets: `work`, and `work-places`, whose lines all go to a place or speak of one.
let each (set: string) = if set = "work-places" then 12 else 20

let problems (each: int) (lines: Line list) =
    [ for key, uses in lines |> List.countBy _.Key do
          if uses > 1 then
              $"{key}: used twice"
      for looks in [ true; false ] do
          let found = lines |> List.filter (fun line -> line.Looks = looks) |> List.length

          if found <> each then
              $"looks {looks}: {found} lines, not {each}" ]

/// Lines of one kind that got the wrong answer at least once: at most one of the 20.
let private mark name wanted (outcomes: JobSets.HubOutcome list) : JobSets.Mark =
    let asked = outcomes |> List.filter (fun outcome -> outcome.Wanted = wanted)

    let wrong = asked |> List.filter (JobSets.hubRight >> not) |> List.map _.Key |> List.distinct

    { Name = name
      Passed = not asked.IsEmpty && wrong.Length <= 1
      Found = $"{wrong.Length} of {asked |> List.distinctBy _.Key |> List.length}" }

let marks (outcomes: JobSets.HubOutcome list) : JobSets.Mark list =
    [ mark "W1 lines that look for work and get a no, at most 1" true outcomes
      mark "W2 lines that do not and get a yes, at most 1" false outcomes ]
