// Which saved runs this build can read and fold (#339, #365). No model.
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval
let ok, bad =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.filter (fun f -> File.Exists(Path.Combine(f, "pages.jsonl")))
    |> Array.Parallel.map (fun f -> match StoryJudge.readStories f with Ok s -> (try s |> List.iter (fun s -> Evolve.ofPages s.Pages |> ignore); f, None with e -> f, Some e.Message) | Error e -> f, Some e)
    |> Array.partition (snd >> Option.isNone)
printfn "ok %d bad %d" ok.Length bad.Length
for f, e in bad do printfn "%s %s" (Path.GetFileName f) (let s = string e in s.Substring(0, min 260 s.Length))
