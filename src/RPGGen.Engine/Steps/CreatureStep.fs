/// The creature questions (#406, docs/design/more-creatures.md section 7): after the Resolver's answer, what is each new
/// creature by its own look, and so which stat block does it get. Core/Creatures.fs decides whom to ask about and what an
/// answer does.
module RPGGen.Engine.CreatureStep

open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Core.Creatures
open RPGGen.Engine.Shared

/// One question: an agent's name, the rule, the question and its answer letters; the letters' odds and what it cost.
type Ask<'call> = string -> string -> string -> string list -> Task<Map<string, float> option * 'call>

let private orders (options: 'option list) = [ options; List.rev options ]

let private put (ask: Ask<'call>) agent wording (order: 'option list) =
    task {
        let! odds, call = ask agent CreaturePrompts.rule (wording order) (letters order.Length)
        return (order, odds), call
    }

/// What kind of thing somebody new is, from their name, concept and look; None: a person, nothing alive, or not sure. With
/// the calls made.
let kind (ask: Ask<'call>) (name: string) (concept: string) (look: string) : Task<Kind option * 'call list> =
    task {
        let! answers =
            orders kinds
            |> untilShort
                (List.forall (surelyPerson >> not))
                (put ask "kindcheck" (CreaturePrompts.kindQuestion name concept look))

        let calls = answers |> List.map snd

        match answers with
        | [ _; _ ] -> return kindOf (answers |> List.map fst), calls
        | _ -> return None, calls
    }

/// Which creature of this kind it is; None: none of them, or not sure.
let within (ask: Ask<'call>) (kind: Kind) name concept look : Task<Creature option * 'call list> =
    task {
        let! answers =
            orders (Creatures.within kind)
            |> inOrder (put ask "creaturecheck" (CreaturePrompts.creatureQuestion name concept look))

        return creatureOf (answers |> List.map fst), answers |> List.map snd
    }

/// What a new character is, from its name, concept and look; None: a person, none of the creatures, or not sure. With the
/// calls made.
let creature (ask: Ask<'call>) (name: string) (concept: string) (look: string) : Task<Creature option * 'call list> =
    task {
        match! kind ask name concept look with
        | Some kind, calls ->
            let! creature, more = within ask kind name concept look
            return creature, calls @ more
        | None, calls -> return None, calls
    }

/// Those who look alike are asked about once ("Skeleton 1", "Skeleton 2"; the first answer's and the repair's).
type Alike = { Concept: string; Look: string }

let private alike (spec: NewCharacter) =
    { Concept = spec.Concept
      Look = spec.Visual }

/// The most creatures asked about after one answer (up to four calls each); the rest keep their block.
let mostAsked = 4

/// The Resolver's answer with the block of each new creature settled; what is known of the page's creatures now, given
/// back for the repair's answer; and the calls, with markers "creatureasked" for each one asked about and
/// "creaturechanged" for each block changed.
let settle
    (engine: Engine)
    (tier: XpAward)
    (world: World)
    (known: Map<Alike, Creature option>)
    (resolution: Resolution)
    ct
    =
    task {
        let unknown =
            resolution.Ops
            |> List.choose (fun op ->
                match op with
                | CreateCharacter spec -> Creatures.asked world spec
                | _ -> None)
            |> List.distinctBy alike
            |> List.filter (fun spec -> not (known.ContainsKey(alike spec)))
            |> List.truncate mostAsked

        let ask: Ask<Llm.CallRecord> =
            fun agent rule question answers -> askOdds engine agent rule question answers ct

        let! answers =
            unknown
            |> inOrder (fun spec ->
                task {
                    let! found, calls = creature ask spec.Name spec.Concept spec.Visual
                    return (alike spec, found), calls
                })

        let known = answers |> List.fold (fun known ((who, found), _) -> Map.add who found known) known

        let ops =
            resolution.Ops
            |> Creatures.settle
                tier
                world
                (Creatures.asked world >> Option.bind (alike >> known.TryFind) >> Option.flatten)

        let changed =
            List.zip resolution.Ops ops |> List.filter (fun (before, after) -> before <> after) |> List.length

        return
            { resolution with Ops = ops },
            known,
            (answers |> List.collect snd)
            @ markers "creatureasked" answers.Length
            @ markers "creaturechanged" changed
    }
