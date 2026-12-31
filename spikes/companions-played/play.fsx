// Eight companions as a player meets them (no model): the sheet they join with, rounds with nobody named, their spells,
// a fall and what wakes them, potions, both rests, /ask, the DM's panel, an order they refuse, leaving, and waiting.
// dotnet fsi spikes/companions-played/play.fsx [name] > report
#load "../refs.fsx"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll"
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let hero, friend, foe = CharacterId "wren", CharacterId "bram", CharacterId "ogre"
let orFail result = match result with Ok value -> value | Error reasons -> failwithf "%A" reasons
let flat value = (sprintf "%A" value).Replace("\n", " ").Replace("  ", "")

let choice name key : Creation.PcChoice =
    let data = (Srd.tryClass key).Value
    let array = (Creation.suggested key).Value
    let best = [ Strength; Dexterity; Constitution; Intelligence; Wisdom; Charisma ] |> List.sortByDescending (Sheet.score array)
    { Name = name; Pronouns = Some Pronouns.They; Concept = "a wanderer"; Looks = "a tall wanderer"; Class = key; Array = array
      Plus2 = best[0]; Plus1 = best[1]; Skills = List.truncate data.SkillCount data.SkillChoices
      Expertise = List.truncate (Creation.expertiseCount key) data.SkillChoices }

let home, barn = LocationId "field", LocationId "barn"
let ctx: Decide.Context = Decide.unchecked (Rng.fixedRolls [ 4 ])
let apply (world: World) ops =
    let after, events, rejected = Decide.applyOps ctx world ops
    rejected |> List.iter (fun rejection -> printfn "  REJECTED %A" rejection.Errors)
    after, events

let party =
    let world =
        Evolve.fold Evolve.empty
            [ StoryBegan({ Title = "t"; Genre = ""; Tone = ""; Magic = ""; Limits = ""; ArtStyle = "" }, home)
              LocationCreated { Id = home; Name = "The Field"; Description = "A field."; Visual = "a field"; Exits = []; Tags = Set.empty } ]
    let world =
        [ "Wren", "fighter"; "Bram", "cleric" ]
        |> List.fold (fun world (name, key) -> Evolve.fold world (Setup.newPc world (orFail (Creation.pc (choice name key))) home |> orFail)) world
    let world =
        [ hero; friend ] |> List.fold (fun (world: World) id -> Evolve.fold world (Xp.gained world world.Characters[id] 2700)) world
    apply world [ CreateLocation { Name = "Barn"; Description = "a barn"; Visual = "a barn"; ConnectTo = Some(Place "here"); WayThere = "a path"; WayBack = "a path"; PartyEntersNow = false } ] |> fst

let day = Evolve.fold party [ TimeAdvanced 600 ]

let person name concept block carrying : Op =
    CreateCharacter { Name = name; Pronouns = Some Pronouns.They; Concept = concept; Visual = "plain clothes"; Description = "calm"
                      StatBlock = block; Attitude = Friendly; Place = Place "here"; Carrying = carrying }

let withFoe (world: World) =
    let bram = world.Characters[friend]
    let stat = (Srd.tryStatBlock "ogre").Value
    Evolve.fold world
        [ CharacterCreated
            { bram with
                Id = foe; Name = "Ogre"; Kind = NonPlayer; Class = None; Attitude = Hostile; StatBlock = Some "ogre"; Level = 1
                Hp = { Current = 200; Max = 200; Temp = 0 }; ArmorClass = stat.Ac; Abilities = stat.Abilities; Attacks = stat.Attacks
                Resources = Map.empty; Spells = None; Equipped = Set.empty; SkillProficiencies = Set.empty; Pronouns = None } ]

let fighting (world: World) =
    let party = world.Party |> List.mapi (fun index id -> { Id = id; Side = PartySide; Initiative = 20 - index; Zone = None })
    Evolve.fold world
        [ FightBegan { Round = 1; Order = party @ [ { Id = foe; Side = FoeSide; Initiative = 2; Zone = Some Close } ]
                       Timers = []; StartedOnPage = 1; Fled = None; Edges = None } ]

let told (roll: RollResult) =
    match roll with
    | Attacked(who, target, what, d20, ac, hit, _, damage) -> $"{Id.character who}->{Id.character target} {what} +{d20.Modifier}={d20.Total} v{ac} hit={hit} dmg={damage}"
    | Refused(who, why) -> $"REFUSED {Id.character who}: {why}"
    | Checked(who, kind, dc, d20, won) -> $"check {Id.character who} {flat kind} {d20.Total} v{dc} {won}"
    | other -> flat other

let state (who: Character) =
    let pools = who.Resources |> Map.toList |> List.map (fun (name, pool) -> $"{name} {pool.Current}/{pool.Max}") |> String.concat ", "
    $"hp {who.Hp.Current}/{who.Hp.Max}+{who.Hp.Temp} {who.Life} [{pools}] conc={flat who.Concentration} active={flat who.Active}"

/// One round; `foeAt`: whom the ogre strikes. Gives the world with the round ended, and the orders played.
let playRound who label (foeAt: CharacterId) (last: PlannedAction list) (orders: PlannedAction list) (world: World) =
    let combat = world.Combat.Value
    let blow = { Actor = foe; Intent = "the ogre swings"; Kind = Attack(foeAt, None) }
    let filled, defaulted = CombatOrders.withDefaults world combat last (orders @ [ blow ])
    let outcome = Round.round (fun _ -> Rng.fixedRolls [ 15; 4 ]) (Set.ofList defaulted) world filled
    printfn "   > %s" label
    filled |> List.filter (fun order -> List.contains order.Actor defaulted) |> List.iter (fun order -> printfn "       DEFAULT %s: %s" order.Intent (flat order.Kind))
    outcome.Rolls |> List.filter (function Skipped _ -> false | _ -> true) |> List.iter (told >> printfn "       %s")
    printfn "       FACTS %s" (Slice.facts world outcome.World outcome.Events |> String.concat " / ")
    outcome.Events |> List.filter (fun event -> event.IsConcentrationStarted || event.IsConcentrationTried || event.IsConcentrationEnded) |> List.iter (flat >> printfn "       HOLDS %s")
    let after = Evolve.fold outcome.World (Round.endRound outcome.World)
    printfn "       LEFT %s" (state after.Characters[who])
    after, filled

let ask (world: World) question =
    printfn "  ASK %s -> %s" question (Ask.answer world (Some hero) question |> Option.defaultValue "(the DM)")

let kinds =
    [ "Pella", person "Pella" "a healer of the village" None [], "cleric"       // as a person of the plan is: a commoner
      "Garrick", person "Garrick" "a watchman" (Some "guard") [], "fighter"
      "Osha", person "Osha" "a novice of the shrine" (Some "priest-acolyte") [], "cleric"
      "Quill", person "Quill" "a mage of the tower" (Some "mage") [], "wizard"
      "Bess", person "Bess" "a hunter with a bow" (Some "scout") [], "ranger"
      "Rusk", person "Rusk" "a big dog" (Some "mastiff") [], ""
      "Fang", person "Fang" "a grey wolf" (Some "wolf") [], ""
      "Bruin", person "Bruin" "a brown bear" (Some "brown-bear") [], "" ]

let only = fsi.CommandLineArgs |> Array.tryItem 1
for name, made, key in kinds |> List.filter (fun (name, _, _) -> only |> Option.forall ((=) name)) do
    let id = CharacterId(name.ToLowerInvariant())
    printfn "\n================ %s" name
    let before, _ = apply day [ made ]
    let stranger = before.Characters[id]
    printfn "  BEFORE %s ac %d class %A block %A attacks %s spells %s" (state stranger) stranger.ArmorClass stranger.Class stranger.StatBlock
        (stranger.Attacks |> List.map _.Name |> String.concat ", ") (flat stranger.Spells)
    let world, events = apply before [ JoinParty(id, key) ]
    let now = world.Characters[id]
    let holds = World.itemsHeldBy id world |> List.map (fun item -> $"{item.Name} x{item.Quantity}") |> String.concat ", "
    printfn "  JOINED level %d xp %d %s ac %d purse %d\n  HOLDS %s" now.Level now.Xp (state now) now.ArmorClass now.Purse holds
    printfn "  FACTS %s" (Slice.facts before world events |> String.concat " / ")
    printfn "  INVARIANTS %A" (Invariants.check before world)
    printfn "  SPELLS %s" (now.Spells |> Option.map (String.concat ", ") |> Option.defaultValue "-")
    let view = StoryView.memberView (fun _ -> []) world now
    printfn "  PARTY PAGE %A level %d %A animal %A powers %s" view.ClassName view.Level view.Concept view.Animal (view.Powers.Features |> List.map _.Name |> String.concat ", ")
    printfn "  STORYTELLER %s" (Slice.stateSlice world [] |> fun text -> text.Split '\n' |> Array.skipWhile (fun line -> not (line.StartsWith $"- {name}")) |> Array.truncate 4 |> String.concat "\n              ")
    for question in
        [ $"How is {name}?"; $"What can {name} do?"; $"What powers does {name} have?"; $"What spells does {name} have?"; $"How many hit points does {name} have?"
          $"What level is {name}?"; $"What is {name} carrying?"; $"What class is {name}?"; $"How many attacks does {name} get?"; $"What is {name}'s armour class?"
          $"How many spell slots does {name} have left?"; $"Who is in the party?"; $"Does {name} level up?" ] do
        ask world question

    let field = world |> withFoe |> fighting
    let act intent kind = { Actor = id; Intent = intent; Kind = kind }
    let wren = { Actor = hero; Intent = "Wren strikes the ogre"; Kind = Attack(foe, Mechanics.weaponInHand world world.Characters[hero]) }
    let play = playRound id
    let one, first = field |> play "nobody names them, round 1" hero [] [ wren ]
    let two, second = one |> play "nobody names them, round 2" hero (CombatOrders.toRepeat world [ first ] []) []
    let blow = act $"{name} attacks the ogre" (Attack(foe, Mechanics.weaponInHand world now))
    let three, third = two |> play "told to strike" hero [] [ blow ]
    three |> play "left out after that" hero (CombatOrders.toRepeat world [ first; second; third ] []) [] |> ignore
    field |> play "told to strike a friend" hero [] [ act $"{name} attacks Bram" (Attack(friend, None)) ] |> ignore

    for spell in now.Spells |> Option.map Set.toList |> Option.defaultValue [] do
        let data = (Spells.tryFind spell).Value
        let at = if Spells.harms data then foe else hero
        let after, cast = field |> play $"casts {spell} (level {data.Level}, {data.Duration})" id [] [ act $"{name} casts {data.Name}" (Cast(SpellId spell, [ at ])) ]
        after |> play $"{spell}: left out next round" hero (CombatOrders.toRepeat world [ cast ] []) [] |> ignore

    // Down, dying, stabilised, healed, rests.
    let down = Evolve.fold field (Harm.damage now (now.Hp.Current + 1) Slashing "the ogre")
    printfn "  DOWN %s" (state down.Characters[id])
    ask down $"How is {name}?"
    let saved, _ = down |> play "down: a death save" hero [] []
    let still = { Actor = friend; Intent = $"Bram binds {name}'s wounds"; Kind = Check($"to stabilise {name}", SkillCheck Medicine, Easy, Normal, None) }
    down |> play "Bram stabilises them" hero [] [ still ] |> ignore
    down |> play "Bram heals them" hero [] [ { Actor = friend; Intent = $"Bram casts Healing Word on {name}"; Kind = Cast(SpellId "healing-word", [ id ]) } ] |> ignore
    let heroDown = Evolve.fold field (Harm.damage field.Characters[hero] 200 Slashing "the ogre")
    if now.Spells |> Option.exists (Set.contains "cure-wounds") then
        let fallen = Evolve.fold field (Harm.damage field.Characters[hero] (field.Characters[hero].Hp.Current + 1) Slashing "the ogre")
        fallen |> play "a hero is down: nobody names them" friend [] [] |> ignore
        fallen |> play "a hero is down: they heal" friend [] [ act $"{name} heals Wren" (Cast(SpellId "cure-wounds", [ hero ])) ] |> ignore
    let spent =
        Evolve.fold world
            [ for KeyValue(pool, _) in now.Resources do ResourceSet(id, pool, 0)
              HitDiceSet(id, 1)
              Damaged(id, now.Hp.Max - 1, Slashing, "x", { now.Hp with Current = 1 }) ]
    let rest kind = Evolve.fold spent (Rest.rest (Rng.fixedRolls [ 4 ]) spent kind)
    for kind in [ ShortRest; LongRest ] do
        let after = (rest kind).Characters[id]
        printfn "  %A %s hd %d/%d" kind (state after) after.HitDice.Current after.HitDice.Max

    // The heroes win a fight, and gain a level, by the fight's own reward.
    let richer =
        let strong = Evolve.fold field [ for member' in field.Party do if not (World.isAnimal field.Characters[member']) then XpGained(member', 3700) ]
        Evolve.fold strong (Xp.awardFightXp strong [ foe ])
    printfn "  LEVELS wren %d, %s %d hp %d" richer.Characters[hero].Level name richer.Characters[id].Level richer.Characters[id].Hp.Max
    // Told to wait; the party goes, comes back.
    let waits = Evolve.fold spent (Escorted.waiting [] spent $"{name}, wait here." [])
    let away, _ = apply waits [ MoveParty barn ]
    printfn "  AWAY party %A" away.Party
    ask away $"Where is {name}?"
    ask away $"How is {name}?"
    let later = Evolve.fold away [ TimeAdvanced 1500 ]
    let back, _ = apply later [ MoveParty home ]
    printfn "  BACK party %A %s" back.Party (state back.Characters[id])
    printfn "  INVARIANTS %A" (Invariants.check later back)
    let left, partEvents = apply world [ LeaveParty(id, Hostile) ]
    let gone = left.Characters[id]
    printfn "  BETRAYS %s attacks %s block %A" (state gone) (gone.Attacks |> List.map (fun line -> $"{line.Name} +{line.ToHit}") |> String.concat ", ") gone.StatBlock
    printfn "  FACTS %s" (Slice.facts world left partEvents |> String.concat " / ")
    let seen world = PlayersView.seen [] "" world
    printfn "  TOLD ON JOINING %s" (Slice.settledFacts (seen before) before world events |> String.concat " / ")
    for line in
        [ "/attack ogre with longbow"; "/attack ogre with mace"; "/attack ogre with spear"; "/attack ogre with shortsword"; "/attack ogre with dagger"; "/attack ogre"; "/attack ogre with bite"
          "/cast bless at wren"; "/cast fire bolt at ogre"; "/dodge"; "/flee"; "/use second wind"; "/help wren" ] do
        match Commands.parse field id line with
        | Error why -> printfn "  TYPED %s -> NO: %s" line why
        | Ok actions ->
            let outcome = Round.round (fun _ -> Rng.fixedRolls [ 15; 4 ]) Set.empty field actions
            printfn "  TYPED %s -> %s | %s" line (actions |> List.map (fun action -> flat action.Kind) |> String.concat "; ")
                (outcome.Rolls |> List.filter (function Skipped _ | Unrolled _ -> false | _ -> true) |> List.map told |> String.concat " / ")
    // A boon that was on them before they joined.
    let blessed =
        [ "shield-of-faith"; "bless"; "aid" ]
        |> List.choose (fun key ->
            let ready = Evolve.fold before [ SpellsSet(friend, before.Characters[friend].Spells.Value.Add key) ]
            match CastSpell.cast (Rng.fixedRolls [ 4 ]) ready { Caster = friend; Spell = key; SlotLevel = None; Targets = [ id ] } with
            | Ok cast -> Some(key, Evolve.fold ready cast.Events)
            | Error why -> printfn "  BOON %s refused %A" key why; None)
    for key, world in blessed do
        let after, _ = apply world [ JoinParty(id, if key = "" then "" else (kinds |> List.pick (fun (other, _, key) -> if other = name then Some key else None))) ]
        printfn "  BOON %s before %s ac %d | after %s ac %d | caster %s" key (flat world.Characters[id].Active) (Checks.armorClass world world.Characters[id])
            (flat after.Characters[id].Active) (Checks.armorClass after after.Characters[id]) (flat after.Characters[friend].Concentration)
    // Outside a fight: a ritual, a boon of some minutes, a cure; and the DM's panel.
    for spell, at in [ "speak-with-animals", []; "guidance", [ hero ]; "bless", [ hero; friend ]; "cure-wounds", [ hero ]; "mage-armor", [ id ]; "goodberry", [] ] do
        if now.Spells |> Option.exists (Set.contains spell) then
            let hurt = Evolve.fold world (Harm.damage world.Characters[hero] 20 Slashing "a fall")
            match CastSpell.cast (Rng.fixedRolls [ 4 ]) hurt { Caster = id; Spell = spell; SlotLevel = None; Targets = at } with
            | Error why -> printfn "  OUTSIDE %s refused %A" spell why
            | Ok cast ->
                let after = Evolve.fold hurt cast.Events
                printfn "  OUTSIDE %s clock +%d | wren hp %d | %s | on the Party page: %A" spell (World.minutes after.Clock - World.minutes hurt.Clock)
                    after.Characters[hero].Hp.Current (state after.Characters[id]) (Ask.spellsOn after |> List.map _.Line)
    for event in events do printfn "  PANEL %s" (DmScreen.words world event)
    // At Hard, with Wren beside the foe: Pack Tactics and Multiattack.
    let hard = Round.roundWith (Some StoryDifficulty.Hard) (fun _ -> Rng.fixedRolls [ 15; 4 ]) Set.empty field [ blow ]
    hard.Rolls |> List.filter _.IsAttacked |> List.iter (told >> printfn "  AT HARD %s")
    printfn "  AT HARD dice %s" (hard.Rolls |> List.choose (function Attacked(_, _, _, d20, _, _, _, _) -> Some(string d20.Advantage) | _ -> None) |> String.concat ", ")
    // Arrows after a shot.
    match World.itemsHeldBy id field |> List.tryFind (fun item -> item.Name = "Longbow") with
    | Some bow ->
        let shot = Round.round (fun _ -> Rng.fixedRolls [ 15; 4 ]) Set.empty field [ act $"{name} shoots" (Attack(foe, Some bow.Id)) ]
        printfn "  ARROWS %A" (World.itemsHeldBy id shot.World |> List.filter (fun item -> item.Name = "Arrows") |> List.map _.Quantity)
    | None -> ()
    // Potions: their own drunk, one given to them as they lie there, one they give a fallen hero; in and out of a fight.
    let give (who: CharacterId) (world: World) =
        apply world [ CreateItem { Name = "Potion of Healing"; Description = ""; Category = ItemCategory.Treasure; SrdKey = None; Worth = None
                                   Destination = Destination(Id.character who); Quantity = 1 } ] |> fst
    let potions (world: World) = world.Items.Values |> Seq.filter (fun item -> item.Name = "Potion of Healing" && not (item.Tags.Contains "destroyed")) |> Seq.length
    let fall who (world: World) = Evolve.fold world (Harm.damage world.Characters[who] (world.Characters[who].Hp.Current + 1) Slashing "a fall")
    let hurt (world: World) = Evolve.fold world (Harm.damage world.Characters[id] (max 1 (world.Characters[id].Hp.Current - 1)) Slashing "a fall")
    let drinks = act $"{name} drinks the healing potion" (NoRoll "a drink")
    let inFight = Round.round (fun _ -> Rng.fixedRolls [ 4 ]) Set.empty (field |> give id |> hurt) [ drinks ]
    printfn "  POTION drunk in a fight: hp %d, potions %d %s" inFight.World.Characters[id].Hp.Current (potions inFight.World) (inFight.Rolls |> List.map told |> String.concat " / ")
    let outside = world |> give id |> hurt
    let after = Evolve.fold outside (Rulings.drinkWith None (Rng.fixedRolls [ 4 ]) outside outside.Characters[id] drinks.Intent)
    printfn "  POTION drunk outside: hp %d, potions %d" after.Characters[id].Hp.Current (potions after)
    for label, start in [ "outside", world; "in a fight", field ] do
        for giver, patient, words in [ hero, id, $"Wren gives {name} a healing potion"; id, hero, $"{name} gives Wren a healing potion" ] do
            let before = start |> give giver |> fall patient
            let after, events = apply before [ Heal(patient, words, HealSize.Light) ]
            let after = Evolve.fold after (Potions.poured before after events [ patient, words ])
            printfn "  POTION %s, %s: hp %d %A, potions %d" label words after.Characters[patient].Hp.Current after.Characters[patient].Life (potions after)
