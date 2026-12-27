// #533, second question: when a fight starts, who stands there outside it, and what does the state know of them? No model.
// Build first. Usage: dotnet fsi spikes/named-foe-533/band.fsx <runs folder> <rows.tsv>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let args = fsi.CommandLineArgs

type Standing =
    { Turn: Saved.Turn
      Foes: Character list
      Person: Character
      /// Made on the same page after the opening as somebody struck.
      Together: bool
      Block: bool
      SameBlock: bool
      Shared: string list
      Tied: bool }

let madeOn (turn: Saved.Turn) id =
    turn.Earlier @ [ turn.Page ]
    |> List.tryPick (fun page ->
        if Evolve.pageEvents page |> List.exists (function CharacterCreated made -> made.Id = id | _ -> false) then Some page.Number else None)

let naming (person: Character) = Cues.namingWords person.Name |> List.map _.ToLowerInvariant() |> Set.ofList

/// A tie of the story's web that puts two people on one side: kin, friends, one serving the other, or both of one faction.
let tied (world: World) (one: Character) (other: Character) =
    let person id = Node.Entity(EntityRef.Character id)
    let true' = world.Links |> List.filter _.Holds |> List.map _.Link

    let direct =
        true'
        |> List.exists (fun link ->
            Set.ofList [ link.From; link.To ] = Set.ofList [ person one.Id; person other.Id ] && link.Kind <> LinkKind.HostileTo)

    let factions id =
        true' |> List.filter (fun link -> link.From = person id && link.To.IsFaction) |> List.map _.To |> Set.ofList

    direct || not (Set.intersect (factions one.Id) (factions other.Id)).IsEmpty

let starts (turn: Saved.Turn) =
    turn.Page.Events
    |> List.tryPick (function FightBegan fight -> Some fight | _ -> None)
    |> Option.map (fun fight ->
        // Those made on this page before the fight began count too.
        let world = turn.Page.Events |> List.takeWhile (_.IsFightBegan >> not) |> Evolve.fold turn.Before
        let isIn id = fight.Order |> List.exists (fun combatant -> combatant.Id = id)
        let foes = fight.Order |> List.filter _.Side.IsFoeSide |> List.choose (fun one -> world.Characters.TryFind one.Id)

        turn, foes,
        World.present world
        |> List.filter (fun person ->
            person.Kind = NonPlayer && person.Life = Alive && not (isIn person.Id) && not (List.contains person.Id world.Party))
        |> List.map (fun person ->
            let page = madeOn turn person.Id

            { Turn = turn
              Foes = foes
              Person = person
              Together = page <> Some 0 && foes |> List.exists (fun foe -> madeOn turn foe.Id = page)
              Block = person.StatBlock.IsSome
              SameBlock = person.StatBlock.IsSome && foes |> List.exists (fun foe -> foe.StatBlock = person.StatBlock)
              Shared = foes |> List.collect (fun foe -> Set.intersect (naming foe) (naming person) |> Set.toList) |> List.distinct
              Tied = foes |> List.exists (tied world person) }))

/// Can the web of ties say anything here at all? Every link that holds, and those that touch the person or a foe.
let web (one: Standing) =
    let world = one.Turn.Before
    let people = one.Person :: one.Foes |> List.map (fun person -> Node.Entity(EntityRef.Character person.Id))
    let links = world.Links |> List.filter _.Holds |> List.map _.Link
    links.Length, links |> List.filter (fun link -> List.contains link.From people || List.contains link.To people) |> List.length

let turns = Saved.stories args[1] |> Seq.collect Saved.turns |> Seq.toList

let fights =
    turns
    |> List.choose starts
    |> List.distinctBy (fun (turn, foes, _) -> (List.last turn.Earlier).Narration, turn.Page.Input, foes |> List.map _.Id)

let standing = fights |> List.collect (fun (_, _, people) -> people)

/// The same people in runs that play one saved story on count once.
let scene (one: Standing) = one.Person.Name, one.Foes |> List.map _.Name |> Set.ofList

let scenes = standing |> List.distinctBy scene
printfn $"{fights.Length} different fight starts; {fights |> List.filter (fun (_, _, people) -> not people.IsEmpty) |> List.length} with somebody outside; {standing.Length} people, {scenes.Length} scenes"

for key, group in scenes |> List.groupBy (fun one -> one.Together, one.SameBlock, not one.Shared.IsEmpty, one.Tied) |> List.sort do
    let together, block, shared, link = key
    printfn $"together={together} sameBlock={block} sharedWord={shared} tied={link}: {group.Length} (with a stat block {group |> List.filter _.Block |> List.length}; friendly {group |> List.filter (fun one -> one.Person.Attitude = Friendly) |> List.length})"

let webs = scenes |> List.map web
printfn $"the web of ties: any link in {webs |> List.filter (fun (all, _) -> all > 0) |> List.length} scenes, one that touches the person or a foe in {webs |> List.filter (fun (_, near) -> near > 0) |> List.length}"

/// Somebody already Hostile who stands beside a running fight and is not in it.
let late =
    turns
    |> List.choose (fun turn ->
        turn.After.Combat
        |> Option.map (fun fight ->
            Encounter.foesAt turn.After turn.After.PartyLocation
            |> List.filter (fun foe -> fight.Order |> List.forall (fun one -> one.Id <> foe.Id))
            |> List.map (fun foe -> turn, foe)))
    |> List.concat

printfn $"Hostile beside a running fight and not in it: {late.Length} pages, {late |> List.distinctBy (fun (turn, foe) -> turn.Run, turn.Story, foe.Id) |> List.length} people in story runs"
for turn, foe in late |> List.distinctBy (fun (turn, foe) -> turn.Run, turn.Story, foe.Id) do
    let order = turn.After.Combat.Value.Order |> List.map (fun one -> Id.character one.Id) |> String.concat ", "
    let double = turn.After.Combat.Value.Order |> List.exists (fun one -> Names.nameKey turn.After.Characters[one.Id].Name = Names.nameKey foe.Name)
    let there = Encounter.foesAt turn.After turn.After.PartyLocation |> List.sumBy Encounter.xp
    printfn $"  LATE {turn.Run} {turn.Story} p{turn.Page.Number} {foe.Name} made={madeOn turn foe.Id}; in the fight: {order}; the name of one in it={double}; XP there {there}, budget {Encounter.budget Encounter.defaultTier turn.After}"

File.WriteAllLines(
    args[2],
    scenes
    |> List.map (fun one ->
        let foes = one.Foes |> List.map (fun foe -> $"{foe.Name}[{foe.StatBlock}]") |> String.concat "; "
        let words = String.concat "," one.Shared
        $"{one.Turn.Run}\t{one.Turn.Story}\t{one.Turn.Page.Number}\t{foes}\t{one.Person.Name}[{one.Person.StatBlock}]\t{one.Person.Attitude}\ttogether={one.Together}\tsameblock={one.SameBlock}\tshared={words}\ttied={one.Tied}\t{one.Person.Concept}"))

/// The readers' sheet: the last two pages, the player's line, whom the heroes strike and one person who stands by. Nothing of
/// what the state knows is told but the person's own description. Story text: it stays in the ignored .run folder.
let cases = scenes |> List.randomShuffleWith (System.Random 5332) |> List.indexed

let sheet =
    [ for index, one in cases do
          let pages = one.Turn.Earlier |> List.rev |> List.truncate 2 |> List.rev |> List.map _.Narration |> String.concat "\n"
          let foes = one.Foes |> List.map _.Name |> String.concat "; "
          $"### {index + 1:D3}\nPages before: {pages}\nThe player writes: {one.Turn.Page.Input}\nThe heroes now fight: {foes}\nThe person asked about: {one.Person.Name} ({one.Person.Concept}; {one.Person.Visual})\n" ]

File.WriteAllLines(args[2] + ".sheet.txt", sheet)

// ---------- the rules against the readers' answers (`<labels.tsv>`: case, A, B) ----------
if args.Length > 3 then
    let labels =
        File.ReadAllLines args[3]
        |> Array.skip 1
        |> Array.map (fun line -> let cells = line.Split '\t' in int cells[0], (cells[1], cells[2]))
        |> Map.ofArray

    let fighter one = one.Person.StatBlock |> Option.exists ((<>) "commoner")
    let wary one = one.Person.Attitude <> Friendly

    let rules =
        [ "everybody there", (fun _ -> true)
          "made on the same page", _.Together
          "same stat block", _.SameBlock
          "shares a name word", (fun one -> not one.Shared.IsEmpty)
          "a fighter's stat block, not friendly", (fun one -> fighter one && wary one)
          "same page, not friendly", (fun one -> one.Together && wary one)
          "same page, a fighter, not friendly", (fun one -> one.Together && fighter one && wary one)
          "shares a name word, a fighter, not friendly", (fun one -> not one.Shared.IsEmpty && fighter one && wary one)
          "shares a name word, a fighter, not friendly, same page", (fun one -> not one.Shared.IsEmpty && fighter one && wary one && one.Together) ]

    let others one = one.Foes |> List.exists (fun foe -> Names.nameKey foe.Name <> Names.nameKey one.Person.Name && not (Set.intersect (naming foe) (naming one.Person)).IsEmpty)
    let unpaid one = not (one.Turn.Before.PaidFoes.Contains one.Person.Id)
    let single one = one.Foes |> List.forall (fun foe -> Names.nameKey foe.Name <> Names.nameKey one.Person.Name)
    let final one = others one && single one && unpaid one && fighter one && wary one
    let rules = rules @ [ "THE RULE: shares a name word, not the same name, a fighter, not friendly, not beaten before", final ]
    let answer index = labels[index + 1]
    let count wanted found = found |> List.filter (fun (index, _) -> wanted (answer index)) |> List.length
    let agreed = cases |> List.filter (fun (index, _) -> fst (answer index) = snd (answer index)) |> List.length
    printfn $"readers agree on {agreed} of {cases.Length}"

    for name, rule in rules do
        let picked = cases |> List.filter (snd >> rule)
        let both = picked |> count (fun (a, b) -> a = "WITH" && b = "WITH")
        let one = picked |> count (fun (a, b) -> (a = "WITH") <> (b = "WITH"))
        printfn $"{name}: picks {picked.Length}; both say WITH {both}, one of them {one}, neither {picked.Length - both - one}"

    for index, one in cases do
        let a, b = answer index
        let shared = String.concat "," one.Shared

        if a = "WITH" || b = "WITH" || (not one.Shared.IsEmpty && fighter one && wary one) then
            let budget = Encounter.budget Encounter.defaultTier one.Turn.Before
            let foes = one.Foes |> List.sumBy Encounter.xp
            printfn $"{index + 1:D3} {one.Turn.Run} {one.Turn.Story} p{one.Turn.Page.Number} {one.Person.Name} [{one.Person.StatBlock.Value}] {one.Person.Attitude} beside {one.Foes |> List.map _.Name}: A={a} B={b} same page={one.Together} shared={shared}; XP foes {foes} + {Encounter.xp one.Person}, budget {budget}"

    // How the fights go that the rule changes: every hero strikes the first foe standing, 1,000 tries each way.
    let inHand (world: World) hero =
        World.itemsHeldBy hero world
        |> List.tryFind (fun item -> item.Kind.IsWeapon && world.Characters[hero].Equipped.Contains item.Id)
        |> Option.map _.Id

    let rec play seed page rounds lastRound foes (world: World) =
        let up (side: CharacterId list) =
            side |> List.filter (fun id -> world.Characters[id].Life = Alive && world.Characters[id].Location = world.PartyLocation)

        let heroes = up world.Party

        if heroes.IsEmpty then "falls"
        elif page > 1 && world.Combat.IsNone then "wins"
        elif rounds = 0 then "goes on"
        else
            let standing =
                match world.Combat with
                | Some fight -> CombatOrders.standingOn world fight FoeSide |> List.map _.Id
                | None -> foes |> List.map fst

            let orders =
                match standing with
                | [] -> []
                | foe :: _ -> heroes |> List.map (fun hero -> { Actor = hero; Intent = $"strikes {world.Characters[foe].Name}"; Kind = Attack(foe, inHand world hero) })

            match Combat.playRoundWith None seed page world foes lastRound orders with
            | None -> "wins"
            | Some round ->
                let after = Evolve.fold world round.Outcome.Events
                play seed (page + 1) (rounds - 1) round.Orders [] (Evolve.fold after (Combat.close after))

    for index, one in cases do
        if final one then
            let world = one.Turn.Page.Events |> List.takeWhile (_.IsFightBegan >> not) |> Evolve.fold one.Turn.Before
            let now = one.Foes |> List.map (fun foe -> foe.Id, Near)

            for hero in World.heroes world do
                let weapon = inHand world hero.Id |> Option.map Id.item
                let line = Sheet.attackWith world hero (inHand world hero.Id)
                printfn $"{index + 1:D3} hero {hero.Name}: HP {hero.Hp.Current} of {hero.Hp.Max}, {hero.Life}, strikes with {weapon} ({line.Name})"

            for title, foes in [ "today", now; "with the companion", now @ [ one.Person.Id, Near ] ] do
                let ends = [ 1..1000 ] |> List.countBy (fun seed -> play (uint64 seed) 1 40 [] foes world)
                printfn $"{index + 1:D3} {one.Person.Name}, {title}: %A{ends}"
