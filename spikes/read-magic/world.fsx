// The world of the survey and of the sequences: a caster of a class and level, a friend, a guard, a wolf and Nan.
#load "../refs.fsx"
open RPGGen.Core

let spec name key : Setup.PcSpec =
    { Name = name; Pronouns = None; Concept = key; Visual = key; Description = key; Class = key
      Abilities = { Str = 10; Dex = 12; Con = 14; Int = 15; Wis = 15; Cha = 15 }
      Skills = (Srd.tryClass key).Value.SkillChoices |> List.truncate (Srd.tryClass key).Value.SkillCount
      Expertise = []; Gear = []; GoldGp = 5 }
let ok = function Ok value -> value | Error reasons -> failwithf "%A" reasons
let worldOf key level =
    let opening: Setup.OpeningSpec =
        { Bible = { Title = "T"; Genre = ""; Tone = ""; Magic = ""; Limits = ""; ArtStyle = "" }
          StartName = "Cliff Foot"; StartDescription = "a beach"; StartVisual = "a beach"
          Party = [ spec "Cass" key; { spec "Bram" "rogue" with Expertise = [] } ]
          Weather = "rain"; StartMinutes = 1000; Brief = None; Given = []; Land = None; Nearby = [] }
    let opened = Evolve.fold Evolve.empty (ok (Setup.opening opening))
    let person name block attitude =
        CreateCharacter { Name = name; Pronouns = None; Concept = name; Visual = name; Description = name; StatBlock = block
                          Attitude = attitude; Place = Place "here"; Carrying = [] }
    let context: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]; AttackedThisPage = Set.empty; Denials = None; MayStopFighting = Set.empty; RoundPage = false; Budget = Decide.Budget.Unchecked }
    let built, _, no = Decide.applyOps context opened [ person "Guard" (Some "guard") Indifferent; person "Wolf" (Some "wolf") Hostile; person "Nan" None Friendly ]
    if not no.IsEmpty then failwithf "%A" no
    let hero = built.Characters[CharacterId "cass"]
    let grown = [ 2 .. level ] |> List.fold (fun (now: World) next ->
        let cass = now.Characters[CharacterId "cass"]
        let now = Evolve.fold now (Spellcasting.levelUp cass next @ ClassFeatures.levelUp cass next)
        { now with Characters = now.Characters.Add(cass.Id, { now.Characters[cass.Id] with Level = next }) }) built
    { grown with Characters = grown.Characters.Remove(CharacterId "wolf").Add(CharacterId "wolf", grown.Characters[CharacterId "wolf"]) }

let cass = CharacterId "cass"
let without who (world: World) = { world with Characters = world.Characters.Remove(CharacterId who) }
let show (world: World) (targets: CharacterId list) (spell: Spells.SpellData) =
    let who = targets |> List.map (World.characterName world) |> String.concat " and "
    let action = { Actor = cass; Intent = $"Cass casts {spell.Name} on {who}"; Kind = Cast(SpellId spell.Key, targets) }
    let played = Mechanics.run (Rng.seeded 7UL) world [ action ]
    let fight = Combat.partyAttacks 1UL 3 world [ action ] |> Combat.startingFoes world
    let events =
        played.Events |> List.map (function
            | ResourceSet(_, pool, left) -> $"slot {pool}={left}"
            | ConcentrationStarted(_, held) -> $"conc(holds {held.Holds.Length})"
            | FeatureStarted(who, held) -> "on " + Id.character who
            | event ->
                let text = sprintf "%A" event
                (text.Split '\n').[0].Replace("CharacterId ", ""))
    let refused = played.Rolls |> List.tryPick (function Refused(_, why) -> Some why | _ -> None)
    match refused with
    | Some why -> $"REFUSED {why}"
    | None -> (if fight.IsEmpty then "" else "FIGHT ") + String.concat "; " events

