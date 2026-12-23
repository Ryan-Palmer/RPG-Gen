/// Changes to the web of links (#226, docs/design/story-arc.md section 14). Pure and with no dice: `change` checks a
/// request and works out each link's record after it; Evolve only copies the records in.
module RPGGen.Core.Links

open FsToolkit.ErrorHandling

/// What the arc writer, a side question or a later op can ask for. Whatever one member of
/// the party hears or finds out, the whole party does (`sharing`).
[<RequireQualifiedAccess>]
type Request =
    | Found of faction: string
    /// The link holds from now on. `openly`: who shares it openly, so each knows the others know. The person it starts
    /// from always knows it, unless it is kinship.
    | Make of link: Link * openly: CharacterId list
    /// It holds no longer. Whoever is not told goes on taking it as true.
    | End of link: Link
    /// `by` says it, true or not, to `hearers`; `overheard` listen unseen. All of them believe it (a caller leaves out
    /// anyone who does not), except the person the link starts from.
    | Tell of link: Link * by: CharacterId * hearers: CharacterId list * overheard: CharacterId list
    /// `who` learns whether it holds.
    | FindOut of who: CharacterId * link: Link

/// Who learns a thing when these people hear it: a party member shares it with the party as it is now.
let sharing (world: World) (ids: CharacterId list) : Set<CharacterId> =
    let heard = Set.ofList ids
    let party = Set.ofList world.Party
    if (Set.intersect heard party).IsEmpty then heard else heard + party

// ---------- Which links can be ----------

/// Kinds that read the same both ways.
let private mutual (kind: LinkKind) = kind.IsSiblingOf || kind.IsSpouseOf || kind.IsRelativeOf || kind.IsNeighbourOf

let private kinship (kind: LinkKind) = kind.IsParentOf || kind.IsSiblingOf || kind.IsSpouseOf || kind.IsRelativeOf

let private feeling (kind: LinkKind) = kind.IsFriendlyTo || kind.IsHostileTo

/// One way to write each link: a mutual one starts from the lesser node.
let normal (link: Link) =
    if mutual link.Kind && link.To < link.From then
        { link with
            From = link.To
            To = link.From }
    else
        link

/// Two different links that cannot both hold: two feelings of one person for another, two kinships of one pair, or
/// two homes of one person (two seats of one faction).
let rivals (first: Link) (second: Link) =
    let sameWay = first.From = second.From && first.To = second.To
    let otherWay = first.From = second.To && first.To = second.From

    first <> second
    && ((feeling first.Kind && feeling second.Kind && sameWay)
        || (first.Kind.IsBasedAt && second.Kind.IsBasedAt && first.From = second.From)
        || (kinship first.Kind && kinship second.Kind && (sameWay || otherWay)))

let private exists (world: World) (node: Node) =
    match node with
    | Node.Entity(Character id) -> world.Characters.ContainsKey id
    | Node.Entity(Item id) -> world.Items.ContainsKey id
    | Node.Entity(Location id) -> world.Locations.ContainsKey id
    | Node.Entity(Quest id) -> world.Quests.ContainsKey id
    | Node.Faction id -> world.Factions.ContainsKey id
    | Node.Secret key -> world.Arc |> Option.exists (fun arc -> arc.Beats |> List.exists (fun beat -> beat.Key = key))

/// Why the link cannot be: a missing end, a link to itself, or a kind that does not fit its ends.
let faults (world: World) (link: Link) : string list =
    let isPerson node =
        match node with
        | Node.Entity(Character _) -> true
        | _ -> false

    let isPlace node =
        match node with
        | Node.Entity(Location _) -> true
        | _ -> false

    let fits =
        match link.Kind with
        | LinkKind.FriendlyTo
        | LinkKind.HostileTo
        | LinkKind.ParentOf
        | LinkKind.SiblingOf
        | LinkKind.SpouseOf
        | LinkKind.RelativeOf
        | LinkKind.NeighbourOf -> isPerson link.From && isPerson link.To
        | LinkKind.Serves -> isPerson link.From && (isPerson link.To || link.To.IsFaction)
        | LinkKind.MemberOf
        | LinkKind.Leads -> isPerson link.From && link.To.IsFaction
        | LinkKind.BasedAt -> (isPerson link.From || link.From.IsFaction) && isPlace link.To
        | LinkKind.Concerns -> link.From.IsSecret && not link.To.IsSecret

    [ for node in [ link.From; link.To ] do
          if not (exists world node) then
              $"{node} does not exist"
      if link.From = link.To then
          "a link needs two different ends"
      if not fits then
          $"{link.Kind} does not fit {link.From} and {link.To}" ]

// ---------- Changes ----------

let private recordOf (world: World) (link: Link) =
    world.Links
    |> List.tryFind (fun record -> record.Link = link)
    |> Option.defaultValue
        { Link = link
          Holds = false
          KnownBy = Set.empty
          Supposed = Set.empty }

/// `who` now take the link as true, and `supposed` is who now thinks who does. The same people drop its rivals: nobody
/// takes both of two rivals as true, or thinks another does.
let private believed (world: World) (link: Link) (who: Set<CharacterId>) (supposed: Set<Supposed>) =
    let record = recordOf world link

    let dropped =
        world.Links
        |> List.filter (fun held -> rivals held.Link link)
        |> List.map (fun held ->
            { held with
                KnownBy = held.KnownBy - who
                Supposed = held.Supposed - supposed })

    { record with
        KnownBy = record.KnownBy + who
        Supposed = record.Supposed + supposed },
    dropped

/// Everyone in `holders` thinks everyone else in `others` takes it as true.
let private supposing (holders: Set<CharacterId>) (others: Set<CharacterId>) =
    Set.ofList
        [ for holder in holders do
              for other in others do
                  if holder <> other then
                      { Holder = holder; Other = other } ]

/// The person a link starts from, who knows their own feelings, master, factions and home. Not kinship: a child may not know
/// a parent, nor a parent a child. Nor a link that reads the same both ways, which starts from neither.
let private subject (link: Link) =
    match link.From with
    | Node.Entity(Character id) when not (kinship link.Kind || mutual link.Kind) -> Set.singleton id
    | _ -> Set.empty

/// The events for the records that did change.
let private changes (world: World) (cause: LinkCause) (records: LinkRecord list) =
    records
    |> List.filter (fun record -> recordOf world record.Link <> record)
    |> List.map (fun record -> LinkChanged(record, cause))

let private require (condition: bool) (problem: string) = if condition then Ok() else Error [ problem ]

let private possible (world: World) (link: Link) =
    match faults world link with
    | [] -> Ok()
    | problems -> Error problems

/// The players decide what their characters feel, and Character.Attitude holds what others feel for the party. Asked only
/// of a link being made or told: a companion keeps the feelings from before they joined.
let private notTheParty (world: World) (link: Link) =
    let isMember node =
        match node with
        | Node.Entity(Character id) -> List.contains id world.Party
        | _ -> false

    require
        (not (feeling link.Kind && (isMember link.From || isMember link.To)))
        "feelings to or from a party member are not links"

let private known (world: World) (ids: CharacterId list) =
    match ids |> List.filter (world.Characters.ContainsKey >> not) with
    | [] -> Ok()
    | missing -> missing |> List.map (fun id -> $"{Id.character id} does not exist") |> Error

/// They are all awake and in one place, so one can hear another.
let private together (world: World) (ids: CharacterId list) =
    let people = ids |> List.choose world.Characters.TryFind

    result {
        do! require (people |> List.forall (fun person -> person.Life = Alive)) "someone there cannot talk or listen"
        do! require ((people |> List.distinctBy _.Location).Length <= 1) "they are not in the same place"
    }

let private make (world: World) (link: Link) (openly: CharacterId list) =
    result {
        do! possible world link
        do! notTheParty world link
        do! known world openly
        do! require (not (recordOf world link).Holds) "the link holds already"

        let who = sharing world openly + subject link
        let record, dropped = believed world link who (supposing who who)
        let ended = dropped |> List.map (fun rival -> { rival with Holds = false })

        return
            changes world (LinkCause.Displaced link) ended
            @ changes world LinkCause.Made [ { record with Holds = true } ]
    }

let private finish (world: World) (link: Link) =
    result {
        let record = recordOf world link
        do! require record.Holds "the link does not hold"

        return
            changes
                world
                LinkCause.Ended
                [ { record with
                      Holds = false
                      KnownBy = record.KnownBy - subject link } ]
    }

let private tell
    (world: World)
    (link: Link)
    (by: CharacterId)
    (hearers: CharacterId list)
    (overheard: CharacterId list)
    =
    result {
        do! possible world link
        do! notTheParty world link
        do! known world (by :: hearers @ overheard)
        do! together world (by :: hearers @ overheard)

        // The speaker alone, even in the party: a companion can tell a secret to the others, or to someone else.
        let speaker = Set.singleton by
        let hearing = sharing world (hearers |> List.except [ by ]) - speaker
        let unseen = sharing world (overheard |> List.except [ by ]) - hearing - speaker
        do! require (not hearing.IsEmpty) "there is no one else to tell"

        // The speaker may be lying, so nothing changes in what they take as true. Nor for the person the link starts
        // from: nobody can be told what they feel or whom they serve, and a party member denies a false claim to the party.
        let openly = speaker + hearing
        let supposed = supposing openly openly + supposing unseen openly
        let about = subject link

        let unmoved = if (recordOf world link).Holds then about else sharing world (Set.toList about)

        let record, dropped = believed world link (hearing + unseen - unmoved) supposed

        match
            changes world (LinkCause.Displaced link) dropped
            @ changes world (LinkCause.Told(by, hearing, unseen)) [ record ]
        with
        | [] -> return! Error [ "they all know it already" ]
        | events -> return events
    }

let private findOut (world: World) (who: CharacterId) (link: Link) =
    result {
        do! possible world link
        do! known world [ who ]

        let finders = sharing world [ who ]
        let record = recordOf world link

        let after, dropped =
            if record.Holds then
                believed world link finders Set.empty
            else
                { record with
                    KnownBy = record.KnownBy - finders },
                []

        match changes world (LinkCause.Displaced link) dropped @ changes world (LinkCause.FoundOut who) [ after ] with
        | [] -> return! Error [ "they know that already" ]
        | events -> return events
    }

/// The events of a request, or why it cannot be.
let change (world: World) (request: Request) : Result<Event list, string list> =
    match request with
    | Request.Found name ->
        let slug = Slug.ofName name

        if slug = "" then
            Error [ "a faction needs a name" ]
        elif world.Factions.Values |> Seq.exists (fun faction -> Slug.ofName faction.Name = slug) then
            Error [ $"{name} exists already" ]
        else
            Ok
                [ FactionFounded
                      { Id = FactionId(Slug.unique (World.idTaken world) slug)
                        Name = name.Trim() } ]
    | Request.Make(link, openly) -> make world (normal link) openly
    | Request.End link -> finish world (normal link)
    | Request.Tell(link, by, hearers, overheard) -> tell world (normal link) by hearers overheard
    | Request.FindOut(who, link) -> findOut world who (normal link)

// ---------- Invariants ----------

/// What is wrong with the web (Invariants.check).
let broken (world: World) : string list =
    let rivalPairs (records: LinkRecord list) =
        List.allPairs records records |> List.filter (fun (first, second) -> rivals first.Link second.Link)

    [ for record in world.Links do
          for problem in faults world record.Link do
              $"link {record.Link}: {problem}"

          if normal record.Link <> record.Link then
              $"link {record.Link} is written the wrong way round"

          // Nobody can be fooled about their own feelings, master or factions.
          for person in subject record.Link do
              if record.KnownBy.Contains person <> record.Holds then
                  $"link {record.Link}: the person it starts from is wrong about themselves"

          let pairs = Set.toList record.Supposed

          for who in Set.toList record.KnownBy @ (pairs |> List.collect (fun pair -> [ pair.Holder; pair.Other ])) do
              if not (world.Characters.ContainsKey who) then
                  $"link {record.Link}: {Id.character who} knows of it but does not exist"

          if pairs |> List.exists (fun pair -> pair.Holder = pair.Other) then
              $"link {record.Link}: someone thinks about their own mind"
      for link, count in world.Links |> List.countBy _.Link do
          if count > 1 then
              $"link {link} has {count} records"
      for first, second in rivalPairs world.Links do
          if first.Holds && second.Holds then
              $"links {first.Link} and {second.Link} both hold"

          if not (Set.intersect first.KnownBy second.KnownBy).IsEmpty then
              $"someone takes both {first.Link} and {second.Link} as true"

          if not (Set.intersect first.Supposed second.Supposed).IsEmpty then
              $"someone thinks another takes both {first.Link} and {second.Link} as true" ]
