// #486, test A of docs/design/clues-heal.md section 5: no model. Every saved story since 22 Dec whose first act could wait at
// a place gets a lead after its opening, and then each kind of loss, before and after a page has sent the party there.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/lead-486/losses.fsx
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= "20261222" && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok stories -> [| for _, _, story in stories -> List.ofSeq story |]
            | Error _ -> [||]
        with _ ->
            [||])
    |> Array.filter (fun story -> not story.IsEmpty && story.Head.Number = 0)
    |> Array.distinctBy _.Head.Narration

let draft: Leads.LeadDraft.Lead =
    { Reason = "find out what this is about"
      Place = "Quillon's Loft"
      Who = "Zephrine Quillon"
      Role = "a netmender"
      Pronouns = None
      Says = "" }

let goalFor (arc: Arc) =
    arc.Cast |> List.tryFind (fun entry -> entry.Kind = CastPlace && entry.Bound.IsNone)

let withPages (page: Page) (events: Event list) (words: string) =
    [ { page with
          Events = page.Events @ events
          Arced = None
          Narration = page.Narration + words } ]

let results =
    stories
    |> Array.Parallel.choose (fun story ->
        let page0 = { story.Head with Summary = ""; Shot = None; Asides = None; Plotted = None }
        let world = Evolve.ofPages [ story.Head ]
        let untouched = Leads.destination (Evolve.ofPages story)
        let old = untouched.IsSome || (Leads.belief story (Evolve.ofPages story)).IsSome

        world.Arc
        |> Option.bind (fun arc -> goalFor arc |> Option.map (fun goal -> arc, goal))
        |> Option.map (fun (arc, goal) ->
            let turned =
                { arc with
                    Beats =
                        arc.Beats
                        |> List.map (fun beat ->
                            if beat.Turn && beat.Act = 1 then
                                { beat with Goal = Some { Place = goal.Key; Far = false; Barrier = ""; Entered = None } }
                            else
                                beat) }

            let withGoal = Evolve.fold world [ ArcDrafted turned ]

            match Leads.ofDraft withGoal 0 { draft with Says = $"It leads to {goal.Name}." } with
            | Error problems -> old, [ "not laid: " + String.concat "; " problems ]
            | Ok laid ->
                let lead = (Evolve.fold withGoal laid).Leads[1]
                let person = match lead.Pointers.Head.Holder with Character id -> id | other -> failwithf "%A" other

                old,
                [ for name, loss in
                      [ "dead", [ LifeChanged(person, Dead) ]
                        "hostile", [ AttitudeChanged(person, Hostile) ]
                        "fled", [ TagSet(Character person, "fled") ] ] do
                      for sent, words in [ false, ""; true, " Ask at Quillon's Loft." ] do
                          let pages = withPages page0 (ArcDrafted turned :: laid @ loss) words
                          let after = Evolve.ofPages pages
                          let named = PlayersView.told pages goal.Name

                          let right =
                              match Leads.wanted pages after with
                              | _ when named -> "named on page 0 already"
                              | Some Leads.Want.New when not sent -> "right"
                              | Some(Leads.Want.More(carriers, true)) when sent && not carriers.IsEmpty ->
                                  // Mended by the first carrier, then the party goes there two pages later.
                                  match
                                      Leads.withPointer
                                          after
                                          carriers
                                          true
                                          { Holder = Leads.carrierId (fst carriers.Head)
                                            Says = $"It leads to {goal.Name}." }
                                  with
                                  | Error problems -> $"WRONG not mended {problems}"
                                  | Ok mended ->
                                      let later =
                                          [ { page0 with Number = 1; Arced = Some mended; Events = []; Narration = "Rain." }
                                            { page0 with
                                                Number = 2
                                                Arced = None
                                                Events = [ PartyMoved(lead.At, after.Party) ]
                                                Narration = "They go." } ]

                                      let pages = pages @ later

                                      match Leads.due pages (Evolve.ofPages pages) "We look around." with
                                      | Some(Leads.Due.Tell(_, _, _, place, _)) when place = goal.Name -> "right, and told there"
                                      | other -> $"WRONG after the mend {other}"
                              | other -> $"WRONG {other}"

                          $"{name}, sent {sent}: {right}" ]))

printfn "%d stories, %d with a place to wait at" stories.Length results.Length
printfn "old stories that the new code changes: %d" (results |> Array.filter fst |> Array.length)
results |> Seq.collect snd |> Seq.countBy id |> Seq.sort |> Seq.iter (printfn "  %A")
