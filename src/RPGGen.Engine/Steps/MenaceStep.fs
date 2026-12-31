/// The plan's dangers can be fought (docs/design/real-dangers.md): the part of the plot step that asks what each of them is,
/// gives them their stat block and has them turn on the heroes. Core (Menaces) says whom, how strong and when.
module RPGGen.Engine.MenaceStep

open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine.Shared
open RPGGen.Engine.MenacePrompts

/// One question: an agent's name, the rule, the question and its answer letters, to the letters' odds.
type Ask = string -> string -> string -> string list -> Task<Map<string, float> option>

let asker (engine: Engine) ct : Ask =
    fun agent rule question answers ->
        task {
            let! odds, _ = askSecretOdds engine agent rule question answers ct
            return odds
        }

/// The share of the odds from which "a person who does not fight" keeps a fighter's block away, whatever leads.
let private plainShare = 0.2

/// The answer that leads with more than half of the odds.
let private leading (shares: ('option * float) list) =
    let answer, share = shares |> List.maxBy snd
    if share > Creatures.leastShare then Some answer else None

let private shareOf answer (shares: ('option * float) list) = shares |> List.find (fst >> (=) answer) |> snd

/// What it is, from both orders; Plain when that is not sure. None: no odds.
let kindOf orders : Kind option =
    Creatures.shares orders
    |> Option.map (fun shares ->
        match leading shares with
        | Some kind when kind = Kind.Bodiless || shareOf Kind.Plain shares < plainShare -> kind
        | _ -> Kind.Plain)

/// Whether it attacks of itself; not when that is not sure. None: no odds.
let attacksOf orders : bool option =
    Creatures.shares orders
    |> Option.map (fun shares -> leading shares = Some Aim.Attacks && shareOf Aim.Never shares < plainShare)

let private put (ask: Ask) agent rule wording (options: 'option list) =
    [ options; List.rev options ]
    |> inOrder (fun order ->
        task {
            let! odds = ask agent rule (wording order) (Creatures.letters order.Length)
            return order, odds
        })

/// Which creature it is, by #406's two questions, with no look: the plan's creatures have none yet.
let private creatureBlocks (ask: Ask) (entry: CastEntry) =
    task {
        let! kinds =
            put
                ask
                "kindcheck"
                CreaturePrompts.rule
                (CreaturePrompts.kindQuestion entry.Name entry.Role "")
                Creatures.kinds

        match Creatures.kindOf kinds with
        | None -> return Creatures.ladder None None
        | Some kind ->
            let! found =
                put
                    ask
                    "creaturecheck"
                    CreaturePrompts.rule
                    (CreaturePrompts.creatureQuestion entry.Name entry.Role "")
                    (Creatures.within kind)

            return Creatures.ladder (Some kind) (Creatures.creatureOf found)
    }

/// What this one of the plan is in a fight; None when the model gave no answer, so that the next page asks again. A band's block
/// is code's own (`BandWords.block`).
let judge (ask: Ask) (entry: CastEntry) : Task<Event option> =
    task {
        let isBand = (BandWords.block entry.Name entry.Role).IsSome

        let! kind =
            if isBand then
                Task.FromResult(Some Kind.Fighter)
            else
                task {
                    let! answers = put ask "menacekind" rule (kindQuestion entry) kinds
                    return kindOf answers
                }

        let! blocks =
            match kind with
            | _ when isBand -> Task.FromResult []
            | Some Kind.Creature -> creatureBlocks ask entry
            | Some Kind.Fighter -> Task.FromResult [ "bandit-captain"; "tough"; "scout"; "bandit" ]
            | Some Kind.Magic -> Task.FromResult [ "cultist-fanatic"; "priest-acolyte"; "cultist" ]
            | _ -> Task.FromResult []

        let! attacks =
            match kind with
            | Some(Kind.Creature | Kind.Fighter | Kind.Magic) ->
                task {
                    let! answers = put ask "menaceaim" rule (aimQuestion entry) aims
                    return attacksOf answers
                }
            | Some _ -> Task.FromResult(Some false)
            | None -> Task.FromResult None

        return attacks |> Option.map (fun attacks -> MenaceJudged(entry.Key, blocks, attacks))
    }

/// The most of them asked about after one page.
let private mostAsked = 3

/// What the plan's dangers are, their blocks, and those who turn on the heroes after the last of `pages`.
let step (ask: Ask) (pages: Page list) : Task<Event list> =
    task {
        let world = Evolve.ofPages pages

        let! judged = Menaces.unjudged world |> List.truncate mostAsked |> inOrder (judge ask)
        let judged = List.choose id judged
        let world = Evolve.fold world judged
        let page = (List.last pages).Number
        // A fight just had was with the danger, or its own, under another name.
        let isFought = pages |> List.rev |> List.truncate Dangers.restPages |> List.exists _.Round.IsSome

        let unmade = if isFought then [] else Menaces.unmade world page
        let made = CastMade.made (uint64 (19 + page)) world unmade
        let made = made @ StoryArc.bind (Evolve.fold world made) page made
        let world = Evolve.fold world made

        let fitted =
            // One after another: two of them made from one world would have the same crossbow.
            Menaces.unfitted world
            |> List.mapFold
                (fun now (person, key) ->
                    let events = CastMade.fitted now person key
                    events, Evolve.fold now events)
                world
            |> fst
            |> List.concat

        let risen = Menaces.turning (Evolve.fold world fitted) (List.last pages)
        return judged @ made @ fitted @ risen
    }
