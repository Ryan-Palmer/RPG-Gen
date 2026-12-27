// How often a word of another place (#469, docs/design/way-on.md) would come in saved stories, by Core's own rule, and
// which condition stops it on the other pages. Each word found is put into the story before the next page is read, as
// the build would. No model. It cannot see what a saved page's writer was asked besides (an answer, an ask to join).
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/event-leads-469/fires.fsx <run folder>...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

for run in fsi.CommandLineArgs[1..] do
    match Images.readSet (Path.Combine(run, "pages.jsonl")) with
    | Error e -> failwithf "%A" e
    | Ok found ->
        for scenario, seed, saved in found do
            let saved = List.ofSeq saved
            let tally = System.Collections.Generic.Dictionary<string, int>()

            let add key =
                tally[key] <- (match tally.TryGetValue key with
                               | true, n -> n
                               | _ -> 0)
                              + 1

            let words = ResizeArray<string>()
            let mutable pages: Page list = []

            for page in saved do
                let mutable page = page

                if not pages.IsEmpty then
                    let before = Evolve.ofPages pages

                    let earlier =
                        if pages.Length > 1 then
                            Some(Evolve.ofPages (List.truncate (pages.Length - 1) pages))
                        else
                            None

                    if WordOfPlace.won before page.Rolls then
                        add "won"

                        if Asked.company before |> List.exists (fun person -> person.Attitude <> Hostile) then
                            add "somebody not hostile"

                        if not (WordOfPlace.speakers before earlier).IsEmpty then
                            add "a friendly speaker"

                        if (Notebook.cluesOnOffer before pages.Length).IsEmpty then
                            add "no clue on offer"

                        if WordOfPlace.quiet pages before then
                            add "quiet"

                        let moved =
                            page.Events
                            |> List.exists (fun event ->
                                match event with
                                | PartyMoved _ -> true
                                | _ -> false)

                        match WordOfPlace.next pages before earlier page.Rolls with
                        | Some word when not moved && page.Round.IsNone ->
                            let number = pages.Length
                            let sentence = WordOfPlace.sentence word

                            page <-
                                { page with
                                    Events =
                                        page.Events
                                        @ [ WordGiven(word.Beat.Key, number, word.Place.Id, sentence) ]
                                    Narration = page.Narration + "\n\n" + sentence }

                            let after = pages @ [ page ]
                            let chart = Chart.ofPages after (Evolve.ofPages after)

                            let onMap =
                                chart.Places
                                |> List.tryFind (fun place -> place.Id = word.Place.Id)
                                |> Option.map (fun place -> $"{place.State}, may set out {place.MaySetOut}")
                                |> Option.defaultValue "not on the map"

                            words.Add $"    page {number}: {word.Speaker.Name} on {word.Place.Name} ({onMap})"
                        | _ -> ()

                pages <- pages @ [ page ]

            let get key =
                match tally.TryGetValue key with
                | true, n -> n
                | _ -> 0

            printfn
                $"""{scenario} {seed} {Path.GetFileName run}: {saved.Length - 1} pages, won {get "won"}; of those: not hostile {get "somebody not hostile"}, friendly speaker {get "a friendly speaker"}, no clue on offer {get "no clue on offer"}, quiet {get "quiet"}; words {words.Count}"""

            for line in words do
                printfn "%s" line
