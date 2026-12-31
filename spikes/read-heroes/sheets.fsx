// The sheet of a hero of each class as it is made, and at each level to 5 (no model).
#load "../refs.fsx"
open RPGGen.Core
open RPGGen.Engine
for data in Srd.classes do
    let choice: Creation.PcChoice =
        let array = (Creation.suggested data.Key).Value
        let best = [ Strength; Dexterity; Constitution; Intelligence; Wisdom; Charisma ] |> List.sortByDescending (Sheet.score array)
        { Name = "Wren"; Pronouns = Some Pronouns.They; Concept = "c"; Looks = "l"; Class = data.Key; Array = array; Plus2 = best[0]; Plus1 = best[1]
          Skills = List.truncate data.SkillCount data.SkillChoices; Expertise = List.truncate (Creation.expertiseCount data.Key) data.SkillChoices }
    let spec = match Creation.pc choice with Ok spec -> spec | Error reasons -> failwithf "%A" reasons
    let start = LocationId "s"
    let world = Evolve.fold Evolve.empty [ StoryBegan({ Title = "t"; Genre = ""; Tone = ""; Magic = ""; Limits = ""; ArtStyle = "" }, start); LocationCreated { Id = start; Name = "S"; Description = ""; Visual = ""; Exits = []; Tags = Set.empty } ]
    let made = match Setup.newPc world spec start with Ok events -> events | Error reasons -> failwithf "%A" reasons
    let world = Evolve.fold world made
    printfn "== %s" data.Key
    (world, [ 0; 300; 900; 2700; 6500 ]) ||> List.fold (fun world xp ->
        let hero = world.Characters[CharacterId "wren"]
        let world = Evolve.fold world (if xp = 0 then [] else Xp.gained world hero (xp - hero.Xp))
        let hero = world.Characters[CharacterId "wren"]
        let scores = hero.Abilities
        let saves = [ Strength; Dexterity; Constitution; Intelligence; Wisdom; Charisma ] |> List.map (SavingThrow >> Sheet.checkBonus hero)
        let attacks = World.itemsHeldBy hero.Id world |> List.filter _.Kind.IsWeapon |> List.map (fun item -> let line = Sheet.attackWith world hero (Some item.Id) in $"{line.Name} {line.ToHit} {line.Damage.Count}d{line.Damage.Sides}+{line.Damage.Bonus}")
        printfn "L%d %d/%d/%d/%d/%d/%d hp%d hd%d ac%d(%d) saves%A spell%A dc%A" hero.Level scores.Str scores.Dex scores.Con scores.Int scores.Wis scores.Cha hero.Hp.Max hero.HitDice.Max hero.ArmorClass (Sheet.armorClass world hero) saves (Sheet.spellAttackBonus hero) (Sheet.spellSaveDc hero)
        printfn "   %s | %s | spells %d: %s" (String.concat "; " attacks) (hero.Resources |> Map.toList |> List.map (fun (name, pool) -> $"{name} {pool.Current}/{pool.Max}") |> String.concat ", ") (hero.Spells |> Option.map _.Count |> Option.defaultValue 0) (hero.Spells |> Option.defaultValue Set.empty |> String.concat ",")
        world) |> ignore
