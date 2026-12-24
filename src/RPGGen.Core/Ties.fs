/// Ordinary ties (#276, docs/design/ordinary-ties.md): somebody the party meets already knows somebody it has not met, in
/// a way that has nothing to do with the plot. Code picks the two people; a question picks how they know each other.
[<RequireQualifiedAccess>]
module RPGGen.Core.Ties

/// The most people one person is asked about.
let most = 3

/// Is the beat about them: does it need them, does a clue to it wait with them, or do its words name them?
let private about (name: string) (key: CastKey option) (beat: Beat) =
    let texts = beat.What :: beat.Lead :: (beat.Routes |> List.map _.Text)

    key
    |> Option.exists (fun key ->
        List.contains key beat.Needs || beat.Routes |> List.exists (fun route -> route.Via = Some key))
    || texts |> List.exists (PlayersView.named name)

let private entryOf (arc: Arc) (person: Character) =
    arc.Cast
    |> List.tryFind (fun entry -> StoryArc.entityOf entry = Some(EntityRef.Character person.Id))

/// What an arc person wants.
let aimOf (world: World) (person: Character) =
    world.Arc |> Option.bind (fun arc -> entryOf arc person) |> Option.bind _.Wants

let private leads (arc: Arc) (entry: CastEntry) = arc.Acts |> List.exists (fun act -> act.Front.Owner = Some entry.Key)

/// Whom `person` may be tied to: people of the arc's cast who are not in the world yet. Nobody who leads a front, on
/// either side, and nobody a beat or the two people's own words join them with: that would be the plot's tie, not an
/// ordinary one. Nor anybody whose words name a party member: whom the party is looking for is the plot's too. Nor anybody
/// who has a tie already.
let others (world: World) (person: Character) : CastEntry list =
    match world.Arc with
    | None -> []
    | Some arc ->
        let own = entryOf arc person

        if own |> Option.exists (fun entry -> leads arc entry || not entry.Kind.IsCastPerson) then
            []
        else
            let words (role: string) (wants: string option) = $"{role} {Option.defaultValue System.String.Empty wants}"
            let mine = words person.Concept (aimOf world person)

            let beats = arc.Beats @ (world.Sides |> List.collect _.Beats)
            let taken = world.Ties.Values |> Seq.choose id |> Seq.map _.To |> Seq.toList
            let ours = world.Party |> List.choose world.Characters.TryFind |> List.map _.Name

            let plotted (other: CastEntry) =
                ours
                |> List.exists (fun name -> PlayersView.named name $"{other.Name} {words other.Role other.Wants}")
                || PlayersView.named other.Name mine
                || PlayersView.named person.Name (words other.Role other.Wants)
                || beats
                   |> List.exists (fun beat ->
                       about person.Name (own |> Option.map _.Key) beat && about other.Name (Some other.Key) beat)

            arc.Cast
            |> List.filter (fun entry ->
                entry.Kind.IsCastPerson
                && not (List.contains entry.Key taken)
                && entry.Bound.IsNone
                && not (leads arc entry)
                && not (plotted entry))
            |> List.truncate most

/// The answers to the question of how two people know each other, and what each means.
let kinds = [ "FAMILY", TieKind.Family; "FRIENDS", TieKind.Friends; "NEIGHBOURS", TieKind.Neighbours ]

/// The answers that mean no tie: one of the two is not one living person, or no kind suits them.
let group = "GROUP"

let none = "NONE"

/// The largest share a no may have in any order: a doubtful tie is no tie.
let private doubt = 0.2

/// The kind of tie two people have, by the odds in each order: the likeliest kind over the orders. None when any order
/// has no odds, or doubts that they have one.
let kindOf (odds: Map<string, float> option list) : TieKind option =
    Odds.sharesInEveryOrder (group :: none :: List.map fst kinds) odds
    |> Option.filter (List.forall (fun share -> share group + share none <= doubt))
    |> Option.map (fun orders ->
        kinds |> List.maxBy (fun (word, _) -> orders |> List.sumBy (fun share -> share word)) |> snd)

/// Is somebody one living person, by the odds of YES in each order? The arc's cast has groups and spirits among its people.
let isPerson (odds: Map<string, float> option list) = Odds.allAtLeast (1.0 - doubt) [ "YES"; "NO" ] "YES" odds

/// The people to be asked about now: beside the party, not hostile, never asked, and with somebody they may know.
let unasked (world: World) : Character list =
    if world.Combat.IsSome then
        []
    else
        Asked.company world
        |> List.filter (fun person ->
            person.Attitude <> Hostile
            && not (world.Ties.ContainsKey person.Id)
            && not (others world person).IsEmpty)

let private node (id: CharacterId) = Node.Entity(Character id)

let private linksOf (kind: TieKind) (one: CharacterId) (other: CharacterId) : Link list =
    let link kind from toward =
        { From = node from
          Kind = kind
          To = node toward }

    match kind with
    | TieKind.Family -> [ link LinkKind.RelativeOf one other ]
    | TieKind.Friends -> [ link LinkKind.FriendlyTo one other; link LinkKind.FriendlyTo other one ]
    | TieKind.Neighbours -> [ link LinkKind.NeighbourOf one other ]

let private kindOfLink (kind: LinkKind) =
    match kind with
    | LinkKind.RelativeOf -> Some TieKind.Family
    | LinkKind.FriendlyTo -> Some TieKind.Friends
    | LinkKind.NeighbourOf -> Some TieKind.Neighbours
    | _ -> None

let private entry (world: World) (tie: Tie) = world.Arc |> Option.bind (StoryArc.tryCast tie.To)

/// The links of the ties whose other person has come into the world since: the two know each other, and nobody else is
/// told. A tie that cannot be a link (a friendship of somebody who has joined the party) stays as it is.
let met (world: World) : Event list =
    [ for KeyValue(who, tie) in world.Ties do
          match tie, tie |> Option.bind (entry world) |> Option.bind StoryArc.entityOf with
          | Some tie, Some(Character other) ->
              yield! linksOf tie.Kind who other |> List.map (fun link -> link, [ who; other ])
          | _ -> () ]
    |> List.fold
        (fun (now, events) (link, both) ->
            // Asked for once: a link that has ended is not made again.
            if now.Links |> List.exists (fun record -> record.Link = Links.normal link) then
                now, events
            else
                match Links.change now (Links.Request.Make(link, both)) with
                | Ok made -> Evolve.fold now made, events @ made
                | Error _ -> now, events)
        (world, [])
    |> snd

/// A tie as the page is told of it. `Here`: the other person is beside the party too.
type Known =
    { Who: Character
      Kind: TieKind
      Other: string
      Here: bool }

/// Every tie of the people beside the party: to somebody not in the world yet, and to people who are.
let private known (world: World) : Known list =
    let company = Asked.company world
    let beside id = company |> List.exists (fun person -> person.Id = id)

    [ for person in company do
          match world.Ties.TryFind person.Id |> Option.flatten with
          | Some tie ->
              match entry world tie with
              | Some other when other.Bound.IsNone ->
                  { Who = person
                    Kind = tie.Kind
                    Other = other.Name
                    Here = false }
              | _ -> ()
          | None -> ()

          for link in Graph.believedBy [ person.Id ] world |> Graph.touching (node person.Id) do
              let far = if link.From = node person.Id then link.To else link.From

              match kindOfLink link.Kind, far with
              | Some kind, Node.Entity(Character other) when not (beside other && other < person.Id) ->
                  { Who = person
                    Kind = kind
                    Other = world.Characters[other].Name
                    Here = beside other }
              | _ -> () ]
    |> List.distinct

/// The pages an untold tie is offered on.
let offers = 4

/// The ties the next page may use, from the pages so far and the player's words: those whose other person the words name,
/// and an untold one while it is fresh. Told: a page has named the other since the tie was made, with this person there.
let toTell (world: World) (pages: Page list) (input: string) : Known list =
    if world.Combat.IsSome then
        []
    else
        match known world with
        | [] -> []
        | ties ->
            // Each page with this person beside the party since they were given a tie (in a sequel: since page 0).
            let together (who: CharacterId) =
                let made (page: Page) =
                    page.Arced
                    |> Option.defaultValue []
                    |> List.exists (fun event ->
                        match event with
                        | TieJudged(asked, _) -> asked = who
                        | _ -> false)

                let since = pages |> List.tryFindIndex made |> Option.map ((+) 1) |> Option.defaultValue 0

                pages
                |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                |> List.tail
                |> List.zip pages
                |> List.skip since
                |> List.filter (fun (page, world) ->
                    page.Round.IsNone
                    && world.Characters.TryFind who
                       |> Option.exists (fun person -> person.Location = world.PartyLocation))
                |> List.map fst

            ties
            |> List.filter (fun tie ->
                PlayersView.named tie.Other input
                || (let pages = together tie.Who.Id

                    pages.Length < offers
                    && not (pages |> List.exists (fun page -> PlayersView.named tie.Other page.Narration))))
