// #444: where the key word of each told secret stood, step by step: the Resolver's state, its beat and ops, the storyteller's state. No model.
//   dotnet fsi spikes/told-secrets/people-route.fsx <runs folder>
#load "../story-bugs/saved.fsx"
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
let wanted =
    [ "20261222-095902-288-place", "compass-long/1", 2, "smuggler"
      "20261222-173725-286-b-new-s2", "foe-32/2", 1, @"debt|owe"
      "20261222-042540-263-dev-new-s2", "compass-woods/2", 9, "debt"
      "20261222-190338-286-c-new", "bell-trouble/1", 1, "stolen"
      "20261224-054833-379-blind-head", "compass-answers/1", 2, @"debt|owe"
      "20261222-190328-286-c-head", "compass-shore/3", 9, "stolen"
      "20261224-054406-379-blind-new", "compass-answers/1", 8, @"tamper|holed|residue"
      "20261224-112603-379-blind2-new", "greyhollow-answers2-c/1", 5, "sheep|bone"
      "20261224-113250-379-blind2-head", "bell-answers2-b/1", 7, "hollow|prayed|faith"
      "20261224-395c-fresh-new", "F09/1", 8, "pouch|brib"
      "20261224-395b-seen-new", "R24/1", 29, "signal|lookout"
      "20261224-395b-seen-new", "R16/1", 43, "essence|vessel" ]
let runs = Saved.stories fsi.CommandLineArgs[1] |> Seq.map (fun (run, story) -> (run, $"{story.Scenario}/{story.Seed}"), (run, story)) |> dict
for run, name, number, words in wanted do
    let turn = Saved.turns runs[(run, name)] |> List.find (fun turn -> turn.Page.Number = number)
    let find label (text: string) =
        let hits = [ for line in text.Split '\n' do if Regex.IsMatch(line, words, RegexOptions.IgnoreCase) then line.Trim() ]
        printfn $"  {label}: {hits.Length}"
        for hit in hits |> List.truncate 4 do
            let at = Regex.Match(hit, words, RegexOptions.IgnoreCase).Index
            printfn $"      ..{hit.Substring(max 0 (at - 90), min 200 (hit.Length - max 0 (at - 90)))}"
    printfn $"\n## {run} {name} p{number}  /{words}/"
    let writing = String.concat "\n" [ turn.Page.Beat; turn.Page.Summary; string turn.Page.Shot ]
    find "resolver's state" (Slice.resolversState turn.Before turn.Earlier)
    let seen = PlayersView.seenOn turn.Earlier turn.Page.Events writing turn.After
    find "beat" turn.Page.Beat
    find "ops" (turn.Page.Requested |> List.map Json.serialize |> String.concat "\n")
    find "storyteller's state" (Slice.narratorsState seen turn.Earlier)
    find "earlier pages" (turn.Earlier |> List.map (fun page -> $"p{page.Number} {page.Narration}") |> String.concat "\n")
    find "PLAYER" turn.Page.Input
