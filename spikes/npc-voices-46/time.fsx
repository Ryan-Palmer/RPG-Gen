// How long the speaker question takes a page in play (#46): each page of a speaker set asked as play asks it, a few passes.
//   dotnet fsi time.fsx <set.jsonl> <passes>
// Needs Gemma in play mode with nothing else on the GPU. The first pass is play's cost: later ones have the page cached.
#r "../../src/RPGGen.Server/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.Diagnostics
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.tail
let http = Cassette.httpClient Cassette.Live
let odds = SideQuestions.speakerOdds (Shared.create http Llm.defaults)

for pass in 1 .. int args[1] do
    let timed =
        [ for item in SpeakerSet.load args[0] do
              let clock = Stopwatch.StartNew()
              let asked = SideQuestions.askSpeakers odds item.Party (Speakers.talkers item.People) item.Narration CancellationToken.None
              let asked = asked.GetAwaiter().GetResult()
              asked |> List.sumBy (fun (_, answers, _) -> answers.Length), clock.Elapsed.TotalSeconds ]

    let seconds = timed |> List.map snd |> List.sort
    let calls = timed |> List.sumBy fst

    printfn
        "pass %d: %d pages, %d calls; a page: median %.2f s, longest %.2f s; a call: %.3f s"
        pass timed.Length calls seconds[seconds.Length / 2] (List.last seconds) (List.sum seconds / float calls)
