// Saved pages from which a play leads into tonight's joins. No model.
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let stories = Saved.stories "I:/Repos/RPGGen/evals/runs" |> Seq.filter (fun (run, _) -> run >= "20261226") |> Array.ofSeq
let hp (w: World) id = let c = w.Characters[id] in $"{c.Name} {c.Hp} ac{c.ArmorClass} {c.Attitude} {c.StatBlock}"
for s in stories do
    try
        let turns = Saved.turns s
        for t in turns do
            let pages = t.Earlier @ [ t.Page ]
            let w = t.After
            let at who = w.Characters.TryFind who |> Option.exists (fun c -> c.Location = w.PartyLocation && c.Life = Alive)
            let label kind text = printfn "%s | %s %s p%d | %s" kind t.Run t.Story t.Page.Number text
            if w.Combat.IsNone then
                for id in Encounter.calmed pages do
                    if at id then label "CALMED" (hp w id)
                match w.Arc with
                | Some arc when arc.Closed.IsNone && w.Serving.IsNone ->
                    StoryArc.current arc |> Option.iter (fun act ->
                        match StoryArc.turnOf act.Number arc with
                        | Some turn when StoryArc.waiting turn ->
                            let left = StoryArc.beatsOf act.Number arc |> List.filter (fun b -> not b.Turn && StoryArc.waiting b) |> List.length
                            for key in turn.Needs do
                                match StoryArc.tryCast key arc |> Option.bind StoryArc.entityOf with
                                | Some(EntityRef.Character id) when at id && not (List.contains id w.Party) && left > 0 -> label "TURN" $"act {act.Number}, {left} wait, {hp w id}"
                                | _ -> ()
                        | _ -> ())
                | _ -> ()
                let held = JobVisit.held w pages |> JobVisit.inFront w
                if not held.IsEmpty then label "JOB" (held |> List.map (fun h -> $"{h.Quest} by {hp w h.By}") |> String.concat "; ")
    with e -> ()
