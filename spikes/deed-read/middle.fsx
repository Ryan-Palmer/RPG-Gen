/// Saved stories cut open at each great moment that was told, in memory: the act's end is taken out of the page that told it, and the
/// story goes on by made-up pages. What does each of them come to? Counts and keys only. No model.
#load "loaded.fsx"
open RPGGen.Core
open RPGGen.Engine

let isEnd (event: Event) = event.IsActEnded || event.IsActBegan || event.IsActDetailed || event.IsBookClosed || event.IsArcEdited || event.IsArcRevised

let opened =
    [ for name, pages in Loaded.stories () do
          for index in 1 .. pages.Length - 1 do
              let page = pages[index]
              let world = Evolve.ofPages (List.truncate index pages)
              for event in Evolve.pageEvents page do
                  match event, (Evolve.ofPages (List.truncate (index + 1) pages)).Arc with
                  | BeatReached(key, _), Some arc when not (StoryArc.fromFile arc) && world.Combat.IsNone ->
                      match StoryArc.tryBeat key arc with
                      | Some beat when beat.Turn && page.Round.IsNone ->
                          let cut =
                              { page with
                                  Events = page.Events |> List.filter (isEnd >> not)
                                  Arced = page.Arced |> Option.map (List.filter (isEnd >> not)) }
                          name, beat.Act = arc.Acts.Length, List.truncate index pages @ [ cut ]
                      | _ -> ()
                  | _ -> () ]
    |> List.distinctBy (fun (name, _, pages) -> (let parts = name.Split '/' in parts[parts.Length - 1]), pages.Length, (List.last pages).Narration)

let results = System.Collections.Generic.List<string>()
let say last case outcome = results.Add $"last={last}  %-34s{case} {outcome}"

for name, last, pages in opened do
    let world = Evolve.ofPages pages
    let number = pages.Length
    match world.Moment, world.Arc with
    | None, _ -> say last "told" "NOT OPEN"
    | Some moment, Some arc ->
        let hero = world.Party.Head
        let act = moment.Act
        let next round events (pages: Page list) =
            pages @ [ { (List.last pages) with Number = pages.Length; Events = events; Arced = None; Plotted = None; Round = round; Actions = []; Rolls = [] } ]
        /// The page's deed as Resolve writes it, then the plot step's own part.
        let page round met events (pages: Page list) =
            let before = Evolve.ofPages pages
            let faced =
                match Deeds.verdict before pages.Length act false met with
                | Some verdict -> Deeds.events before.Arc.Value pages.Length verdict
                | None -> []
            let pages = next round (events @ faced) pages
            if round.IsSome then pages else
            let unread = Deeds.unread pages
            let world = Evolve.fold (Evolve.ofPages pages) unread
            let without = Deeds.without world (pages.Length - 1)
            let last = List.last pages
            List.truncate (pages.Length - 1) pages @ [ { last with Arced = Some(unread @ without) } ]
        let state (pages: Page list) =
            let world = Evolve.ofPages pages
            let arc = world.Arc.Value
            let ended = (StoryArc.tryAct act arc).Value.Ended.IsSome
            if not ended then (if world.Moment.IsSome then (if (Deeds.facing world |> Option.exists _.Told.IsSome) then "open, before them" else "open, elsewhere") else "OPEN, NO MOMENT")
            else
                let next = if arc.Acts.Length = act then (if StoryArc.closing world then "may close" else "CANNOT CLOSE") else (match StoryArc.current arc with Some a when a.Number = act + 1 -> "next act" | _ -> "NO NEXT ACT")
                let line = match Deeds.told world act with Some line when line.EndsWith "came off." -> "came off" | Some line when line.Contains "price" -> "failed" | Some line when line.Contains "left it" -> "left" | Some _ -> "over before" | None -> "NO LINE"
                $"ended ({line}), {next}"
        let deed ok = Faced.Deed(hero, "the deed", None, ok)
        let away = world.Locations.Keys |> Seq.tryFind (fun id -> id <> world.PartyLocation && world.Parts.TryFind(id, world.PartyLocation) <> Some true && world.Parts.TryFind(world.PartyLocation, id) <> Some true && not (World.isAt world id))
        let case label pages = say last label (state pages)
        case "told" pages
        case "a page of looking" (pages |> page None [] [])
        case "deed won" (pages |> page None [ deed true ] [])
        case "deed lost once" (pages |> page None [ deed false ] [])
        case "deed lost on three pages" (pages |> page None [ deed false ] [] |> page None [] [] |> page None [ deed false ] [] |> page None [ deed false ] [])
        case "two heroes, one won one lost" (pages |> page None [ deed false; deed true ] [])
        match away with
        | Some away ->
            let left = pages |> page None [] [ PartyMoved(away, world.Party) ]
            case "left" left
            let back = left |> page None [] [ PartyMoved(world.PartyLocation, world.Party) ]
            case "left and came back" back
            if last then case "came back, deed won" (back |> page None [ deed true ] [])
        | None -> ()
        let foe = world.Characters.Values |> Seq.tryFind (fun who -> not (List.contains who.Id world.Party) && who.Life = Alive)
        match foe with
        | Some foe ->
            let fight: Combat = { Round = 1; Order = [ { Id = foe.Id; Side = FoeSide; Initiative = 12; Zone = None } ]; Timers = []; StartedOnPage = number; Fled = None; Edges = None }
            let here = CharacterMoved(foe.Id, world.PartyLocation)
            let won = pages |> page (Some 1) [] [ here; FightBegan fight; FightEnded FightEnd.Won ]
            case "fight won on one page, no verdict yet" won
            case "fight won on one page, then a journey" (won |> page None [] [])
            let lost = pages |> page (Some 1) [] [ here; FightBegan fight; FightEnded FightEnd.Surrendered ]
            case "fight lost, foe still there" (lost |> page None [] [])
            let gone = pages |> page (Some 1) [] [ here; FightBegan fight ] |> page (Some 2) [] [ FightEnded FightEnd.Surrendered; CharacterMoved(foe.Id, away |> Option.defaultValue world.PartyLocation) ]
            case "fight lost, foe gone" (gone |> page None [] [])
        | None -> ()
        // The next book after each end.
        if last then
            for label, ok in [ "good", true; "bad", false ] do
                let over = if ok then pages |> page None [ deed true ] [] else pages |> page None [ deed false ] [] |> page None [ deed false ] [] |> page None [ deed false ] []
                let closed = over |> next None [ BookClosed over.Length ]
                match Sequel.ofBook "x" closed with
                | Ok sequel ->
                    let owner = arc.Acts |> List.last |> _.Front.Owner |> Option.bind (fun key -> StoryArc.tryCast key arc) |> Option.bind StoryArc.entityOf
                    let carried = match owner with Some(EntityRef.Character id) when world.Characters[id].Life <> Dead -> (if sequel.World.Characters.ContainsKey id then "owner carried" else "owner stays behind") | _ -> "no living owner"
                    let faults = Invariants.check Evolve.empty sequel.World
                    say last $"next book after a {label} end" $"{carried}, faults {faults.Length}"
                | Error _ -> say last $"next book after a {label} end" "REFUSED"
        // The page that ended the act is torn out.
        case "deed won, page torn out" (pages |> page None [ deed true ] [] |> fun after -> List.truncate (after.Length - 1) after)
        // What the last page's writer is told, by what ended the act.
        if last then
            let told label (pages: Page list) =
                let note = ArcPrompts.lastPageNote (Evolve.ofPages pages) pages
                let has (words: string) = if note.Contains words then "yes" else "no"
                say last $"last page after: {label}" ("came off " + has "It came off." + ", failed " + has "It failed" + ", never learned " + has "never learned")
            told "deed won" (pages |> page None [ deed true ] [])
            told "price" (pages |> page None [ deed false ] [] |> page None [ deed false ] [] |> page None [ deed false ] [])
            match foe with
            | Some foe ->
                let fight how = pages |> page (Some 1) [] [ CharacterMoved(foe.Id, world.PartyLocation); FightBegan { Round = 1; Order = [ { Id = foe.Id; Side = FoeSide; Initiative = 12; Zone = None } ]; Timers = []; StartedOnPage = number; Fled = None; Edges = None }; FightEnded how; if how.IsSurrendered then CharacterMoved(foe.Id, away.Value) ] |> page None [] []
                told "fight won" (fight FightEnd.Won)
                told "fight lost, foe gone" (fight FightEnd.Surrendered)
            | None -> ()
            told "nothing left" (pages |> next None [ MomentFaced(act, number, Faced.NothingLeft); ActEnded(act, number) ])
        // As the log keeps it.
        let events = [ MomentFaced(act, 3, deed true); MomentFaced(act, 3, Faced.Fought(false, [ hero ])); MomentFaced(act, 3, Faced.Left); MomentFaced(act, 3, Faced.NothingLeft); MomentWeighed(moment.Beat, Some "x", 3) ]
        if Json.deserialize<Event list> (Json.serialize events) <> Ok events then say last "log" "NOT KEPT"
    | _ -> say last "told" "NO ARC"
printfn "moments cut open: %d" opened.Length
results |> Seq.countBy id |> Seq.sort |> Seq.iter (fun (line, count) -> printfn "%-90s %d" line count)
