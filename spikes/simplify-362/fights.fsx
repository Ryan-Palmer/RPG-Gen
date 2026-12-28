// #362: do two builds play the same fights? No model. Run it as run.sh does (SCRIPT=fights). `--runs`: run or story folders.
// From saved worlds, fights of up to six rounds with seeded orders of every kind, at every difficulty, with heroes of every
// class and foes of every stat block. One hash a fight. `said-<shard>.txt` counts each reason, roll and event that came up
// (digits and names left out), so that what no fight reached can be read. `--show <key>` writes one fight in full.
#load "../../.run/s362/refs.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open Microsoft.FSharp.Reflection
open RPGGen.Core
open RPGGen.Engine
#nowarn "3886"

let argument name =
    let args = fsi.CommandLineArgs
    args |> Array.tryFindIndex ((=) name) |> Option.map (fun at -> args[at + 1])

let out = argument "--out" |> Option.get
let shard, shards = (argument "--shard" |> Option.get).Split '/' |> fun parts -> int parts[0], int parts[1]
let show = argument "--show"
let hash (text: string) = SHA256.HashData(Encoding.UTF8.GetBytes text)
let short (text: string) = Convert.ToHexString(hash text).Substring(0, 12)
let writer = new StreamWriter(Path.Combine(out, $"shard-{shard}.txt"))
let said = Collections.Generic.Dictionary<string, int>()
let count (what: string) = said[what] <- (match said.TryGetValue what with | true, times -> times + 1 | _ -> 1)
let caseOf (value: 'a) = (FSharpValue.GetUnionFields(value, typeof<'a>) |> fst).Name

type Line = { Scenario: string; Seed: int; Page: Page }
type Keyed = { Key: string; Repeat: int option; Page: Page }

let pick (random: Random) (items: 'a list) = items[random.Next items.Length]
let sometimes (random: Random) percent = random.Next 100 < percent

/// The saved world with heroes of any class and level, foes here with any stat block, and some already hurt.
let staged (random: Random) (world: World) =
    let hero (hero: Character) =
        if World.isAnimal hero || sometimes random 30 then
            hero
        else
            let casters = Srd.classes |> List.filter (fun data -> not (Spellcasting.pools data.Key 5).IsEmpty)
            let monks = Srd.classes |> List.filter (fun data -> data.Key = "monk")
            let data = pick random (if sometimes random 50 then casters elif sometimes random 30 then monks else Srd.classes)
            let level = 1 + random.Next 5
            let pools = Seq.append (Map.toSeq (Features.pools data.Key level hero.Abilities)) (Map.toSeq (Spellcasting.pools data.Key level)) |> Map.ofSeq
            { hero with Class = Some data.Key; Level = level; Equipped = (if sometimes random 60 then Set.empty else hero.Equipped); Resources = pools; Spells = Some(Spells.spells |> List.map _.Key |> List.filter (fun _ -> sometimes random 60) |> Set.ofList) }

    let hurt (one: Character) =
        match random.Next 14 with
        | 0 -> { one with Conditions = one.Conditions.Add(Prone, None) }
        | 1 -> { one with Conditions = one.Conditions.Add(Grappled, None) }
        | 2 -> { one with Conditions = one.Conditions.Add(Stunned, None) }
        | 3 -> { one with Hp = { one.Hp with Current = 0 }; Life = Down; Conditions = one.Conditions.Add(Unconscious, None) }
        | 4 | 5 -> { one with Hp = { one.Hp with Current = max 1 (one.Hp.Current / 3) } }
        | _ -> one

    let foe (one: Character) =
        let block = if sometimes random 25 then List.filter (fun (block: Srd.StatBlock) -> block.Breath.IsSome) Srd.statBlocks |> pick random else pick random Srd.statBlocks
        let hp = if sometimes random 50 then 4 + random.Next 12 else 20 + random.Next 40
        { one with StatBlock = Some block.Key; Attacks = block.Attacks; Life = Alive; Attitude = (if sometimes random 85 then Hostile else Indifferent); Location = world.PartyLocation; Hp = { Current = hp; Max = hp; Temp = 0 } }

    let foes =
        world.Characters.Values |> Seq.filter (fun one -> one.Kind = NonPlayer && not (List.contains one.Id world.Party)) |> Seq.sortBy (fun one -> one.Location <> world.PartyLocation) |> Seq.truncate (1 + random.Next 4) |> List.ofSeq

    let changed =
        [ for one in world.Party |> List.choose world.Characters.TryFind -> hurt (hero one)
          if world.Combat.IsNone then
              for one in foes -> foe one ]

    { world with Characters = changed |> List.fold (fun all one -> all.Add(one.Id, one)) world.Characters }, foes

let words = [ "strikes"; "throws the dagger at"; "throws his sword at"; "grapples"; "shoves and pushes away"; "trips"; "slips past"; "lunges with the longsword at"; "tells everyone to give up," ]

let order (random: Random) (world: World) (actor: Character) : PlannedAction * RulingAnswer option =
    let near = world.Combat |> Option.map (fun fight -> CombatOrders.fighters world fight) |> Option.filter (List.isEmpty >> not) |> Option.defaultValue [ actor.Id ]
    let foes = world.Combat |> Option.map (Edges.foes world) |> Option.filter (List.isEmpty >> not) |> Option.defaultValue near
    let target = if sometimes random 85 then pick random foes else (if sometimes random 10 then CharacterId "nobody" else pick random (near @ List.ofSeq world.Characters.Keys))
    let weapons = World.itemsHeldBy actor.Id world |> List.filter _.Kind.IsWeapon |> List.map (fun item -> Some item.Id)
    let name = world.Characters.TryFind target |> Option.map _.Name |> Option.defaultValue "somebody"
    let skill () = pick random [ SkillCheck Athletics; SkillCheck Acrobatics; SkillCheck Stealth; SkillCheck Medicine; SkillCheck Persuasion; SkillCheck Intimidation; AbilityCheck Dexterity; AbilityCheck Strength ]
    let exits = Commands.exits world |> List.map _.To

    let kind =
        match random.Next 24 with
        | 0 | 1 | 2 | 3 | 4 | 5 -> Attack(target, pick random (None :: weapons))
        | 6 | 7 | 8 -> Contest(skill (), target, pick random [ SkillCheck Athletics; SkillCheck Perception; SavingThrow Dexterity ])
        | 9 | 10 | 11 -> Check("trying", skill (), pick random [ Easy; Medium; Difficulty.Hard ], Normal, None)
        | 12 | 13 | 14 ->
            let blows = Spells.spells |> List.filter (fun spell -> Spells.harms spell || (match spell.Key with Spells.Carried _ -> true | _ -> false)) |> List.map _.Key |> Set.ofList
            let known = actor.Spells |> Option.map (fun known -> if sometimes random 80 then Set.intersect known blows else known) |> Option.map List.ofSeq |> Option.filter (List.isEmpty >> not) |> Option.defaultValue [ Spells.spells.Head.Key ]
            Cast(SpellId(pick random known), (if sometimes random 15 then [] elif sometimes random 20 then near else [ target ]))
        | 15 | 16 | 17 ->
            let own = Features.usable |> List.filter (Features.canUse actor.Class actor.Level)
            UseFeature(FeatureId (pick random (if own.IsEmpty then Features.usable else own)).Key, (if sometimes random 30 then None else Some target))
        | 18 -> Dodge "on guard"
        | 19 -> Flee(if exits.IsEmpty || sometimes random 10 then world.PartyLocation else exits.Head)
        | 20 -> Yield "enough"
        | 21 -> NoRoll "looking"
        | 22 -> Impossible "no such thing"
        | _ -> pick random [ TakeRest ShortRest; Help actor.Id; Breathe "Fire Breath" ]

    let answer =
        match random.Next 10 with
        | 0 | 1 | 2 | 3 | 4 | 5 -> Some(EdgeAnswer(target, pick random [ Opening; Hinder; GiveUp; Clear; NoEdge ]))
        | 6 | 7 -> Some(ContestAnswer(pick random [ Grapple; ShoveDown; PushAway; NoHold ]))
        | 8 -> Some(TendAnswer(Some(pick random near)))
        | _ -> None

    { Actor = actor.Id; Intent = (if sometimes random 15 then $"{actor.Name} {pick random words} them" else $"{actor.Name} {pick random words} {name}"); Kind = kind }, answer

let ordersOf (random: Random) (world: World) =
    let party = world.Party |> List.choose world.Characters.TryFind
    let exits = Commands.exits world |> List.map _.To
    let all kind = [ for hero in party -> { Actor = hero.Id; Intent = "goes with the others"; Kind = kind }, None ]

    match random.Next 14 with
    | 0 when not exits.IsEmpty -> all (Flee exits.Head) @ (if sometimes random 50 then [ order random world party.Head ] else [])
    | 1 -> all (Yield "enough")
    | _ ->
        [ for hero in party do
              for _ in 1 .. pick random [ 0; 1; 1; 1; 1; 2; 2; 3 ] do
                  order random world hero
          if sometimes random 5 then
              order random world (pick random (List.ofSeq world.Characters.Values)) ]

let tidy (world: World) (text: string) =
    let nameless = world.Characters.Values |> Seq.sortByDescending _.Name.Length |> Seq.fold (fun (text: string) one -> text.Replace(one.Name, "X")) text
    Text.RegularExpressions.Regex.Replace(nameless, @"\d+", "N")

let fight (key: string) (saved: World) (page: int) =
    let random = Random(BitConverter.ToInt32(hash key, 0))
    let world, foes = staged random saved
    let difficulty = pick random [ None; Some StoryDifficulty.Gentle; Some StoryDifficulty.Normal; Some StoryDifficulty.Hard; Some StoryDifficulty.Hard ]
    let seed = uint64 (random.Next())
    let zoned = foes |> List.map (fun foe -> foe.Id, pick random [ Close; Close; Near; Near; Far ])
    let text = StringBuilder()
    let tell (line: string) = text.Append(line).Append('\n') |> ignore

    let rec play round (world: World) lastRound =
        if round < 6 then
            let given = ordersOf random world
            let orders = given |> List.map fst
            let answers: RulingAnswers = given |> List.choose (fun (order, answer) -> answer |> Option.map (fun answer -> (order.Actor, order.Intent), answer)) |> Map.ofList
            let wants = if round = 0 && sometimes random 40 then [ for foe in foes -> foe.Id, pick random [ FoeAim.Rob; FoeAim.DriveOff; FoeAim.Feed ] ] else []
            tell $"attacks {Json.serialize (Combat.partyAttacks seed (page + round) world orders)}"

            match Combat.playRoundAnswered wants answers difficulty seed (page + round) world (if world.Combat.IsNone then zoned else []) lastRound orders with
            | None -> tell "no fight"
            | Some played ->
                let outcome = played.Outcome
                let close = Combat.close outcome.World
                for roll in outcome.Rolls do
                    match roll with
                    | Refused(_, reason) | Skipped(_, reason) -> count $"{caseOf roll}: {tidy world reason}"
                    | _ -> count $"roll {caseOf roll}"
                for event in outcome.Events @ close do count $"event {caseOf event}"
                for order in played.Orders do count $"order {caseOf order.Kind}"

                let ops = [ for id in world.Characters.Keys |> Seq.truncate 5 do yield! [ AddCondition(id, Prone, None); AddCondition(id, Poisoned, None) ] ]
                tell $"{Json.serialize (outcome.Rolls, outcome.Events, outcome.Fallbacks, outcome.Added, outcome.Turns, outcome.Demanded)}"
                tell $"{Json.serialize played.Orders} {Json.serialize played.Defaulted} {played.FoeFallbacks} {played.Round} {Json.serialize played.Fight}"
                for KeyValue(id, taken) in outcome.Taken do tell $"{Id.character id} {short (Json.serialize taken.Began)} {taken.Events.Length}"
                tell $"%A{Combat.ending outcome.World played.Fight} {Json.serialize close}"
                tell (Json.serialize (Combat.stopCauses world orders outcome.Rolls, Combat.dropResolverProne played.Fight outcome.Rolls outcome.Events ops, Combat.dropResolverOps played.Fight ops))
                tell (Json.serialize (CombatOrders.leftOutByCommand world played.Fight orders, CombatOrders.targets world played.Fight PartySide, CombatOrders.targets world played.Fight FoeSide, CombatOrders.actors world played.Fight PartySide, CombatOrders.fighters world played.Fight, Edges.foes world played.Fight, FoeAi.leader world played.Fight))
                tell (CombatOrders.question world world.Party)
                let after = Evolve.fold outcome.World close
                tell (short (Json.serialize after))
                if after.Combat.IsSome then play (round + 1) after played.Orders

    let starts = [ StartFight(foes |> List.map _.Id, sometimes random 50, "an ambush") ]
    tell (Json.serialize (Combat.ambushWith difficulty seed page { world with Combat = None } starts))
    play 0 world []
    text.ToString()

let mutable at = 0

for run in File.ReadAllLines((argument "--runs").Value) do
    let stories =
        try
            if File.Exists(Path.Combine(run, "story.json")) then
                match Store.loadWith ignore (Store.StoriesRoot(Path.GetDirectoryName run)) (Path.GetFileName run) with
                | Ok story -> [ "story", story.Pages ]
                | Error _ -> []
            else
                File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
                |> Array.choose (fun line ->
                    match Json.deserialize<Line> line, Json.deserialize<Keyed> line with
                    | Ok line, _ -> Some($"{line.Scenario}-s{line.Seed}", line.Page)
                    | _, Ok line -> Some($"{line.Key}-r{line.Repeat}", line.Page)
                    | _ -> None)
                |> Array.groupBy fst
                |> Array.map (fun (story, lines) -> story, lines |> Array.map snd |> List.ofArray)
                |> List.ofArray
        with _ ->
            []

    for story, pages in stories do
        at <- at + 1

        if at % shards = shard && not pages.IsEmpty then
            for index in 0 .. pages.Length - 1 do
                if index % 4 = 2 || pages[index].Events |> List.exists (fun event -> event.IsFightBegan || event.IsRoundBegan) then
                    let world = Evolve.ofPages (List.take (index + 1) pages)

                    for variant in 1 .. 3 do
                        let key = $"{Path.GetFileName run}/{story}/{index}/{variant}"

                        if show.IsNone || show = Some key then
                            let text = try fight key world (index + 1) with error -> count ("RAISED " + error.GetBaseException().Message); "RAISED " + error.GetBaseException().Message
                            writer.WriteLine $"{key}\t{short text}\t{text.Length}"
                            if show = Some key then File.WriteAllText(Path.Combine(out, "show.txt"), text)

        writer.Flush()

writer.Close()
File.WriteAllLines(Path.Combine(out, $"said-{shard}.txt"), said |> Seq.map (fun pair -> $"{pair.Value}\t{pair.Key}"))
