// Mark 4 of #433: records whose event this build's rule, asked again of the saved page, would leave out. No model.
//   dotnet fsi spikes/story-bugs/opening-check.fsx <runs folder> <part of the run names>
#load "saved.fsx"

open RPGGen.Core
open RPGGen.Engine

for run, story in Saved.stories fsi.CommandLineArgs[1] do
    if run.Contains fsi.CommandLineArgs[2] then
        let first = List.head story.Pages
        let world = Evolve.ofPages [ { first with Arced = None } ] // the world as it was when page 0 was recorded

        match world.Arc with
        | Some arc when arc.Opening.Situation <> "" ->
            let event = arc.Opening.Situation
            let bare = { first with Summary = first.Summary.Replace($" As it began: {event}", "") }
            let hidden = PlayersView.namesHidden (PlayersView.seen [ bare ] "" world) event
            let due = (ArcPrompts.openingRecord world bare).Contains event

            if due <> first.Summary.Contains event || not due then
                let told = $"{bare.Summary}\n{first.Narration}".ToLowerInvariant()
                printfn $"\n{run} {story.Scenario}/{story.Seed} due {due} there {first.Summary.Contains event}\n  EVENT {event}"
                printfn $"  hidden in the world: {hidden}"

                for entry in arc.Cast do
                    if PlayersView.named entry.Name event then
                        printfn $"  cast: {entry.Name} {entry.Kind} bound {entry.Bound} told {Cues.namingWords entry.Name |> List.filter (fun word -> Cues.hasWord (word.ToLowerInvariant()) told)}"

                printfn $"  PAGE {first.Narration}"
        | _ -> ()
