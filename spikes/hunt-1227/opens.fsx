// Does a page's word open an arc-made name? `PlayersView.opensPerson` itself, on the smugglers of the compass story. No model.
#load "../story-bugs/saved.fsx"

open RPGGen.Core

match RPGGen.Eval.StoryJudge.readStories "I:/Repos/RPGGen/evals/runs/20261227-164052-hunt-typed-3" with
| Error reason -> printfn $"{reason}"
| Ok stories ->
    let turn =
        stories
        |> Seq.collect (fun story -> Saved.turns ("typed-3", story))
        |> Seq.find (fun turn -> turn.Page.Number = 21 && turn.Before.Characters.Values |> Seq.exists (fun person -> person.Name = "The Smugglers"))

    let smugglers = turn.Before.Characters.Values |> Seq.find (fun person -> person.Name = "The Smugglers")

    for text in
        [ "He did not notice the hooded smugglers watching him."
          "Behind them the smugglers shifted within the treeline."
          "The smugglers froze, their hands near their blades."
          "Behind them the Smugglers shifted within the treeline." ] do
        printfn $"{PlayersView.opensPerson turn.Before smugglers text} | {text}"
