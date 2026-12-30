#load "books.fsx"
open RPGGen.Core
open Books
let rows =
    all |> List.map (fun book ->
        let world = Evolve.ofPages book.Ready
        let seen = PlayersView.seen book.Ready "" world
        let events = book.Ready |> List.collect Evolve.pageEvents
        let others = world.Characters.Values |> Seq.filter (fun who -> who.Kind <> PlayerCharacter && not (List.contains who.Id world.Party)) |> List.ofSeq
        let known = others |> List.filter (fun who -> PlayersView.showsCharacter seen who.Id)
        let named = known |> List.filter (fun who -> Names.isNamedPerson who.Name && Srd.talks who.StatBlock)
        let ok = named |> List.filter (fun who -> who.Attitude <> Hostile && who.Life = Alive)
        let ids = ok |> List.map _.Id
        let party = set world.Party
        let mutable w = Evolve.empty
        let mutable gifts, takes, up, down, healed, quests = [], [], [], [], [], []
        for e in events do
            (match e with
             | ItemTransferred(item, HeldBy t) when List.contains t ids ->
                (match w.Items.TryFind item |> Option.map _.Holder with Some(HeldBy f) when party.Contains f -> gifts <- t :: gifts | _ -> ())
             | ItemTransferred(item, HeldBy t) when party.Contains t ->
                (match w.Items.TryFind item |> Option.map _.Holder with Some(HeldBy f) when List.contains f ids -> takes <- f :: takes | _ -> ())
             | AttitudeChanged(id, a) when List.contains id ids -> if a = Friendly then up <- id :: up else down <- id :: down
             | Healed(id, _, _) when List.contains id ids -> healed <- id :: healed
             | _ -> ())
            w <- Evolve.evolve w e
        let bound = ok |> List.filter (fun who -> world.Arc.Value.Cast |> List.exists (fun c -> StoryArc.entityOf c = Some(EntityRef.Character who.Id)))
        let questNames = ok |> List.filter (fun who -> world.Quests.Values |> Seq.exists (fun q -> PlayersView.named who.Name (q.Title + " " + q.Goal)))
        let mentions n = ok |> List.filter (fun who -> (book.Ready |> List.filter (fun p -> PlayersView.named who.Name p.Summary) |> List.length) >= n)
        let c l = l |> List.distinct |> List.length
        printfn "%-24s others %2d known %2d named %2d living-friendly %2d (arc cast %d) dead %d | gifts %d takes %d up %d down %d healed %d quests %d/%d hooksTaken %d promises %d | in 2+ summaries %d"
            book.Scenario others.Length known.Length named.Length ok.Length bound.Length (named |> List.filter (fun w -> w.Life = Dead && w.Attitude <> Hostile) |> List.length)
            (c gifts) (c takes) (c up) (c down) (c healed) questNames.Length world.Quests.Count (world.Hooks |> List.filter _.Taken.IsSome |> List.length) world.Promises.Length (mentions 2).Length
        ok.Length, c gifts, c takes, (mentions 2).Length, questNames.Length)
let any f = rows |> List.filter f |> List.length
printfn "of %d: any living %d, gifts %d, takes %d, 2+ summaries %d, quest names %d" rows.Length (any (fun (a,_,_,_,_) -> a>0)) (any (fun (_,a,_,_,_) -> a>0)) (any (fun (_,_,a,_,_) -> a>0)) (any (fun (_,_,_,a,_) -> a>0)) (any (fun (_,_,_,_,a) -> a>0))
