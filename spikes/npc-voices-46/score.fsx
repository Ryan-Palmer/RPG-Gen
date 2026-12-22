// Score the text rules on a labelled speaker set (#46). dotnet fsi score.fsx <set.jsonl>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#load "Rules.fs"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Spikes

type Item =
    { Source: string
      Party: CharacterId list
      People: Character list
      Narration: string
      Speakers: string list }

let scored =
    File.ReadAllLines(fsi.CommandLineArgs[1])
    |> List.ofArray
    |> List.map (Json.deserialize<Item> >> Result.defaultWith failwith)
    |> List.collect (fun item ->
        let quotes = Rules.quotes item.Party item.People item.Narration

        if quotes.Length <> item.Speakers.Length then
            failwith $"{item.Source}: {quotes.Length} quotes, {item.Speakers.Length} labels"

        List.zip quotes item.Speakers
        |> List.map (fun (quote, label) ->
            let given = quote.Speaker |> Option.map Id.character |> Option.defaultValue "narrator"
            item, quote, label, given))

let judged = scored |> List.filter (fun (_, _, label, _) -> label <> "either")
let wrong = judged |> List.filter (fun (_, _, label, given) -> given <> "narrator" && given <> label)
let theirs = judged |> List.filter (fun (_, _, label, _) -> label <> "narrator")
let right = theirs |> List.filter (fun (_, _, label, given) -> given = label)

printfn $"quotes {scored.Length}, judged {judged.Length}"
printfn $"WrongVoice {wrong.Length} of {judged.Length}"
printfn $"RightVoice {right.Length} of {theirs.Length}"

for item, quote, label, given in judged do
    if label <> given then
        printfn $"  {item.Source}: {label}, given {given}: {item.Narration.Substring(quote.Start, quote.Length)}"
