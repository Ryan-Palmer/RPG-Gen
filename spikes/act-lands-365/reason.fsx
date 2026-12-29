// Act 1 written again from saved plans, for the reason to go on (#365): docs/design/map-acts-build.md section 3d.
//   dotnet fsi spikes/act-lands-365/reason.fsx <out.txt> <times> <run folder>:<scenario> ...      Gemma, through gpu.sh
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let say (line: string) = printfn $"{line}"; File.AppendAllText(args[1], line + "\n")

for source in args[3..] do
    let at = source.LastIndexOf ':'
    let stories = StoryJudge.readStories source[.. at - 1] |> Result.defaultWith (fun error -> failwith $"{error}")
    let story = stories |> List.find (fun story -> story.Scenario = source[at + 1 ..])
    let first = story.Pages.Head

    // The plan as its first call left it: act 1's events not yet written.
    let bare = { first with Events = first.Events |> List.filter (_.IsActDetailed >> not); Arced = None }
    let world = Evolve.ofPages [ bare ]
    let next = (StoryArc.tryAct 2 world.Arc.Value).Value
    say $"\n#### {story.Scenario} -> {next.Land}\nACT 2: {next.Question} Front: {next.Front.Name}, of {next.Front.Owner}, wants: {next.Front.Wants}"

    for time in 1 .. int args[2] do
        match (ArcStep.detailAct (ArcStep.writer engine) world [ bare ] 1 0 CancellationToken.None).Result with
        | Ok(ActDetailed(_, beats, _), problems) ->
            say $"-- {time}"
            for beat in beats do say $"""{if beat.Turn then "TURN" else "    "} {beat.What}"""
            say $"BEYOND {beats |> List.tryPick _.Beyond}\nPROBLEMS {problems}"
        | other -> say $"-- {time} {other}"
