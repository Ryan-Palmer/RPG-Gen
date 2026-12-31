// Each class from level 1 to 5 as a player meets it (no model): the page's line at each level, the Party page, what /ask
// says of each power, three rounds with every power the class can ask for, what is told of them, and both rests.
// dotnet fsi spikes/classes-1-to-5/play.fsx [class] > report
#load "../refs.fsx"
open RPGGen.Core
open RPGGen.Engine

let hero, friend, foe = CharacterId "wren", CharacterId "bram", CharacterId "ogre"
let orFail result = match result with Ok value -> value | Error reasons -> failwithf "%A" reasons

let choice name key : Creation.PcChoice =
    let data = (Srd.tryClass key).Value
    let array = (Creation.suggested key).Value
    let best = [ Strength; Dexterity; Constitution; Intelligence; Wisdom; Charisma ] |> List.sortByDescending (Sheet.score array)
    { Name = name; Pronouns = Some Pronouns.They; Concept = "a wanderer"; Looks = "a tall wanderer"; Class = key; Array = array
      Plus2 = best[0]; Plus1 = best[1]; Skills = List.truncate data.SkillCount data.SkillChoices
      Expertise = List.truncate (Creation.expertiseCount key) data.SkillChoices }

let start = LocationId "field"
let made key =
    let world =
        Evolve.fold Evolve.empty
            [ StoryBegan({ Title = "t"; Genre = ""; Tone = ""; Magic = ""; Limits = ""; ArtStyle = "" }, start)
              LocationCreated { Id = start; Name = "The Field"; Description = "A field."; Visual = "a field"; Exits = []; Tags = Set.empty } ]
    [ "Wren", key; "Bram", "cleric" ]
    |> List.fold (fun world (name, key) -> Evolve.fold world (Setup.newPc world (orFail (Creation.pc (choice name key))) start |> orFail)) world

let withFoe block (world: World) =
    let bram = world.Characters[friend]
    let stat = (Srd.tryStatBlock block).Value
    Evolve.fold world
        [ CharacterCreated
            { bram with
                Id = foe; Name = "Ogre"; Kind = NonPlayer; Class = None; Attitude = Hostile; StatBlock = Some block; Level = 1
                Hp = { Current = 200; Max = 200; Temp = 0 }; ArmorClass = stat.Ac; Abilities = stat.Abilities
                Resources = Map.empty; Spells = None; Equipped = Set.empty; SkillProficiencies = Set.empty; Purse = bram.Purse; Pronouns = None } ]

let fighting (world: World) =
    let one id side zone initiative = { Id = id; Side = side; Initiative = initiative; Zone = zone }
    Evolve.fold world
        [ FightBegan { Round = 1; Order = [ one hero PartySide None 20; one friend PartySide None 15; one foe FoeSide (Some Close) 5 ]
                       Timers = []; StartedOnPage = 1; Fled = None; Edges = None } ]

let pools (character: Character) =
    character.Resources |> Map.toList |> List.map (fun (name, pool) -> $"{name} {pool.Current}/{pool.Max}") |> String.concat ", "

let act intent kind = { Actor = hero; Intent = intent; Kind = kind }
let told (roll: RollResult) =
    match roll with
    | Attacked(who, target, what, d20, ac, hit, critical, damage) -> $"{Id.character who}->{Id.character target} {what} {d20.Faces}{d20.Advantage} +{d20.Modifier}={d20.Total} v{ac} hit={hit} dmg={damage}"
    | Refused(who, why) -> $"REFUSED {Id.character who}: {why}"
    | Checked(who, kind, dc, d20, won) -> $"check {Id.character who} %A{kind} {d20.Faces}{d20.Advantage}+{d20.Modifier} v{dc} {won}"
    | other -> (sprintf "%A" other).Replace("\n", " ")

let playRound label (world: World) orders =
    let streams _ = Rng.fixedRolls [ 15; 4 ]
    let foeBlow = { Actor = foe; Intent = "the ogre swings at Wren"; Kind = Attack(hero, None) }
    let outcome = Round.round streams Set.empty world (orders @ [ foeBlow ])
    printfn "   > %s" label
    outcome.Rolls |> List.filter (function Skipped _ -> false | _ -> true) |> List.iter (told >> printfn "       %s")
    printfn "       FACTS %s" (Slice.facts world outcome.World outcome.Events |> String.concat " / ")
    let after = outcome.World.Characters[hero]
    printfn "       LEFT %s hp %d/%d" (pools after) after.Hp.Current after.Hp.Max
    outcome.World

let weaponOf (world: World) =
    Mechanics.weaponInHand world world.Characters[hero]

let only = fsi.CommandLineArgs |> Array.tryItem 1
for data in Srd.classes |> List.filter (fun data -> only |> Option.forall ((=) data.Key)) do
    printfn "\n================ %s" data.Name
    (made data.Key, [ 0; 300; 900; 2700; 6500 ])
    ||> List.fold (fun world xp ->
        let before = world.Characters[hero]
        let world = Evolve.fold world (if xp = 0 then [] else Xp.gained world before (xp - before.Xp))
        let now = world.Characters[hero]
        printfn "\n---- %s level %d: hp %d ac %d prof +%d" data.Name now.Level now.Hp.Max now.ArmorClass (Sheet.proficiency now)
        Powers.brought before now |> Option.iter (printfn "  PAGE %s")
        match Powers.growth before now with [] -> () | lines -> printfn "  STORYTELLER %s" (String.concat "; " lines)
        let sheet = Powers.sheet now
        for power in sheet.Features do
            let uses = power.Uses |> Option.map (fun uses -> $" [{uses.Left}/{uses.Of}]") |> Option.defaultValue ""
            printfn "  SHEET %s%s %s %s" power.Name uses power.Told (power.Back |> Option.defaultValue "")
        for level in sheet.Spells do
            let slots = level.Slots |> Option.bind _.Uses |> Option.map (fun uses -> $" {uses.Left}/{uses.Of}") |> Option.defaultValue ""
            printfn "  SPELLS %s%s: %s" level.Title slots (level.Spells |> List.map _.Name |> String.concat ", ")
        // /ask
        for power in (if now.Level = 5 then sheet.Features else []) do
            for question in [ $"What does {power.Name} do?"; $"How many uses of {power.Name} do I have left?" ] do
                match Ask.answer world (Some hero) question with
                | Some answer -> printfn "  ASK %s -> %s" question answer
                | None -> printfn "  ASK %s -> (the DM)" question
        for question in (if now.Level < 5 then [] else [ "What can I do?"; "How many attacks do I get?"; "What powers do I have?"; "What is my armour class?"; "What level am I?" ]) do
            printfn "  ASK %s -> %s" question (Ask.answer world (Some hero) question |> Option.defaultValue "(the DM)")
        // three rounds: the plain blow, then every power the class can ask for, each from a fresh fight, then all spent
        let hurt = { now.Hp with Current = max 1 (now.Hp.Max / 2) }
        let field = Evolve.fold (withFoe "ogre" world) [ Damaged(hero, now.Hp.Max - hurt.Current, Slashing, "x", hurt) ] |> fighting
        let weapon = weaponOf field
        let blow = act "Wren strikes the ogre" (Attack(foe, weapon))
        playRound "a plain blow" field [ blow ] |> ignore
        let usable = Features.usable |> List.filter (Features.canUse now.Class now.Level)
        for entry in usable do
            let target = match entry.Aim with Features.Self -> None | Features.Foe -> Some foe | Features.Another | Features.Anyone -> Some friend
            let using = act $"Wren uses {entry.Name}" (UseFeature(FeatureId entry.Key, target))
            let orders = if entry.Timing = Features.FullAction then [ using ] else [ using; blow ]
            playRound $"{entry.Name}, round 1" field orders |> fun after ->
                let next label (world: World) = playRound $"{entry.Name}, {label}" (Evolve.fold world (Round.endRound world)) [ blow ]
                after |> next "round 2" |> next "round 3" |> ignore
        // both rests, with all of it spent
        let spent =
            Evolve.fold world
                [ for KeyValue(name, pool) in now.Resources do ResourceSet(hero, name, 0)
                  HitDiceSet(hero, now.HitDice.Max)
                  Damaged(hero, now.Hp.Max - 1, Slashing, "x", { now.Hp with Current = 1 }) ]
        let rested kind = (Evolve.fold spent (Rest.rest (Rng.fixedRolls [ 4 ]) spent kind)).Characters[hero]
        let short, long = rested ShortRest, rested LongRest
        printfn "  SHORT %s | hp %d hd %d/%d" (pools short) short.Hp.Current short.HitDice.Current short.HitDice.Max
        printfn "  LONG %s | hp %d hd %d/%d" (pools long) long.Hp.Current long.HitDice.Current long.HitDice.Max
        world)
    |> ignore
