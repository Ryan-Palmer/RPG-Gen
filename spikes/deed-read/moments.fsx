/// The saved great moments, as if their acts had stayed open: fights there and whom against, where the party goes next, rolls that
/// carry an actor's own saving throw. Counts and keys only. No model.
#load "loaded.fsx"
open RPGGen.Core
open RPGGen.Engine

let all = [ for s in Loaded.stories () -> Loaded.turns s ]
let count (xs: string list) = xs |> List.countBy id |> List.sort |> List.iter (fun (k, n) -> printfn "%-70s %d" k n)
let entity arc key = StoryArc.tryCast key arc |> Option.bind StoryArc.entityOf

[ for turns in all do
    let turns = Array.ofList turns
    for i in 0 .. turns.Length - 1 do
      let t = turns[i]
      match t.After.Arc with
      | None -> ()
      | Some arc ->
        for e in Evolve.pageEvents t.Page do
          match e with
          | BeatReached(key, _) ->
            match StoryArc.tryBeat key arc with
            | Some beat when beat.Turn && not (StoryArc.fromFile arc) ->
                let last = beat.Act = arc.Acts.Length
                let place = t.After.PartyLocation
                yield $"moments last={last}"
                let owner = arc.Acts |> List.tryFind (fun a -> a.Number = beat.Act) |> Option.bind _.Front.Owner |> Option.bind (entity arc)
                let needs = beat.Needs |> List.choose (entity arc)
                let related = Option.toList owner @ needs |> List.choose (function EntityRef.Character c -> Some c | _ -> None)
                if last then yield $"last: owner bound={owner.IsSome} needs a bound person={(not related.IsEmpty)} own place={(StoryArc.placeOf arc beat).IsSome}"
                // fights at the place in the next 6 pages
                let next = turns[i + 1 .. min (turns.Length - 1) (i + 6)] |> Array.takeWhile (fun n -> n.Before.PartyLocation = place)
                for n in next do
                    for ev in Evolve.pageEvents n.Page do
                        match ev with
                        | FightEnded ending ->
                            let foes = (n.Page :: (n.Earlier |> List.rev |> List.takeWhile (fun p -> p.Round.IsSome))) |> List.collect Evolve.pageEvents |> List.tryPick (function FightBegan c -> Some(c.Order |> List.filter _.Side.IsFoeSide |> List.map _.Id) | _ -> None) |> Option.defaultValue []
                            let meets = foes |> List.exists (fun f -> List.contains f related)
                            yield $"fight there: foes needed or owner={meets}, bound people known={(not related.IsEmpty)}"
                        | _ -> ()
                match Array.tryItem (i + 1) turns with
                | Some n when n.Page.Round.IsNone && n.After.PartyLocation <> place ->
                    let partOf = n.After.Parts.TryFind(n.After.PartyLocation, place)
                    let wholeOf = n.After.Parts.TryFind(place, n.After.PartyLocation)
                    yield $"next page elsewhere: last={last} here is part of moment's={partOf} moment's is part of here={wholeOf}"
                    let moved = related |> List.exists (fun c -> World.tryCharacter c n.After |> Option.exists (fun p -> p.Location = n.After.PartyLocation && not (List.contains c n.After.Party)))
                    if moved then yield $"   and somebody it needs is with them there: last={last}"
                | _ -> ()
                if last then
                    let w = turns[min (turns.Length - 1) (i + 1)].After
                    if related |> List.exists (fun c -> w.Bound.ContainsKey c) then yield "last: somebody needed tied up"
                    if related |> List.exists (fun c -> List.contains c w.Party) then yield "last: somebody needed in the party"
                    if related |> List.exists (fun c -> World.tryCharacter c w |> Option.exists (fun p -> p.Life <> Dead && p.Location <> place && not (List.contains c w.Party))) then yield "last: somebody needed alive elsewhere"
            | _ -> ()
          | _ -> () ]
|> count

printfn "--- rolls"
[ for turns in all do
    for t in turns do
      if t.Page.Round.IsNone && t.Page.Actions.Length = 1 then
        let who = t.Page.Actions.Head.Actor
        let kinds = t.Page.Rolls |> List.choose (function Checked(w, SavingThrow _, _, _, ok) when w = who -> Some("save", ok) | Checked(w, _, _, _, ok) when w = who -> Some("check", ok) | Checked(_, SavingThrow _, _, _, ok) -> Some("other's save", ok) | Checked _ -> Some("other's check", false) | Contested(w,_,_,_,ok) when w = who -> Some("contest", ok) | _ -> None)
        if kinds.Length > 1 || kinds |> List.exists (fun (k, _) -> k = "save") then $"%A{t.Page.Actions.Head.Kind.IsCheck} check action: {kinds}" ]
|> count
printfn "stories not read: %d" Loaded.refused
