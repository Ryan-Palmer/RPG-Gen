// #367: every stat block in Core read against the text of the SRD 5.2.1 (offline).
// Usage: dotnet fsi spikes/stat-blocks-367/check.fsx <srd.txt>   (pdftotext of SRD_CC_v5.2.1.pdf; build RPGGen.slnx first)
// Prints each difference. Two are expected: the acolyte's extra Radiant damage is a cut (#346), and the text has lost the
// minus sign of the young white dragon's Intelligence save. Gear that Core has no key for is not compared.
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let lines =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> Array.map (fun line -> line.Replace('−', '-').Replace('–', '-').Replace('’', '\'').Trim())
    // Page breaks fall inside blocks.
    |> Array.filter (fun line ->
        line <> "" && not (line.StartsWith "=== PAGE") && line <> "System Reference Document 5.2.1" && not (Regex.IsMatch(line, @"^\d+$")))

let kind =
    Regex @"^(Tiny|Small|Medium|Large|Huge|Gargantuan)( or Small)? (Swarm|Aberration|Beast|Celestial|Construct|Dragon|Elemental|Fey|Fiend|Giant|Humanoid|Monstrosity|Ooze|Plant|Undead).*,"

let heads = lines |> Array.indexed |> Array.filter (fun (index, line) -> index > 0 && kind.IsMatch line) |> Array.map fst

/// The block's text as one line, a hyphen at a line's end closed up.
let textOf (name: string) =
    heads
    |> Array.tryFindIndex (fun head -> lines[head - 1] = name)
    |> Option.map (fun place ->
        let last = if place + 1 < heads.Length then heads[place + 1] - 2 else lines.Length - 1
        Regex.Replace(String.concat " " lines[heads[place] .. last], @"(\w)- (\w)", "$1$2").Replace("\t", " "))

let words text = Regex.Replace(text, @"\s+", " ")
let dice (it: Dice) = $"{it.Count}d{it.Sides}" + (if it.Bonus = 0 then "" elif it.Bonus > 0 then $" + {it.Bonus}" else $" - {-it.Bonus}")
let signed number = if number < 0 then string number else $"+{number}"
let spaced (name: string) = Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ").Replace("Sleight Of", "Sleight of")

let skills = [ Acrobatics; AnimalHandling; Arcana; Athletics; Deception; History; Insight; Intimidation; Investigation; Medicine; Nature; Perception; Performance; Persuasion; Religion; SleightOfHand; Stealth; Survival ]
let types = [ Acid; Bludgeoning; Cold; Fire; Force; Lightning; Necrotic; Piercing; DamageType.Poison; Psychic; Radiant; Slashing; Thunder ]

let differences (block: Srd.StatBlock) =
    match textOf block.Name with
    | None -> [ "not found in the text" ]
    | Some text ->
        let text = words text
        let says what (part: string) = if text.Contains part then [] else [ $"{what}: the SRD does not say \"{part}\"" ]
        let same what ours theirs = if ours = theirs then [] else [ $"{what}: ours {ours}, SRD {theirs}" ]
        let section start = 
            // From its heading to the next one of the block's head.
            let found = Regex.Match(text, $@" {start} (.*?)(?= (?:Skills|Resistances|Vulnerabilities|Immunities|Gear|Senses|Languages|CR) )")
            if found.Success then found.Groups[1].Value else ""

        let bonus = Srd.blockProficiency block
        let scores = block.Abilities
        let modifier score = Rules.modifier score

        let ability (name: string) kind score =
            let save = modifier score + (if List.contains kind block.Saves then bonus else 0)
            let found = Regex.Match(text, $@"\b{name} (\d+) ([+-]\d+) ([+-]?\d+)", RegexOptions.IgnoreCase)
            let theirs = found.Groups[1].Value, int found.Groups[2].Value, int found.Groups[3].Value
            same name (string score, modifier score, save) theirs

        let theirSkills =
            Regex.Matches(section "Skills", @"([A-Z][A-Za-z ]+?) ([+-]\d+)") |> Seq.map (fun one -> one.Groups[1].Value, one.Groups[2].Value) |> Seq.sort |> Seq.toList

        let ourSkills =
            [ for skill in skills do
                  let own = modifier (Sheet.score scores (Rules.skillAbility skill))
                  if List.contains skill block.Expertise then spaced (string skill), signed (own + 2 * bonus)
                  elif List.contains skill block.Skills then spaced (string skill), signed (own + bonus) ]
            |> List.sort

        let theirTypes start =
            let listed = (section start).Split ';' |> Array.head
            types |> List.map string |> List.filter (fun one -> Regex.IsMatch(listed, $@"\b{one}\b"))

        let ourTypes pick = block.Traits |> List.choose pick |> List.map string |> List.sort

        let attacks =
            [ for line in block.Attacks do
                  let found = Regex.Match(text, $@"\b{line.Name}\. (Melee or Ranged|Melee|Ranged) Attack Roll: ([+-]\d+)(.*?)Hit: \d+ (?:\((.*?)\) )?(\w+) damage(?: plus \d+ \((.*?)\) (\w+) damage)?")
                  let added = Srd.addedDamage line.Name (Some block.Key) |> List.map (fun (it, kind) -> dice it, string kind)
                  let theirs = if found.Groups[7].Success then [ found.Groups[6].Value, found.Groups[7].Value ] else []
                  yield! same $"{line.Name} to hit, dice, type" (signed line.ToHit, dice line.Damage, string line.DamageType) (found.Groups[2].Value, found.Groups[4].Value, found.Groups[5].Value)
                  yield! same $"{line.Name} adds" added theirs
                  if line.Ranged <> found.Groups[1].Value.Contains "Ranged" then $"note, {line.Name}: SRD \"{found.Groups[1].Value}\", ours Ranged = {line.Ranged}"
                  let after = text.Substring found.Index
                  let own = Regex.Match(after.Substring 5, @"^.*?(?= [A-Z][\w']+(?: [A-Z][\w']+)*(?: \(.*?\))?\. |$)").Value
                  let prone = own.Contains "it has the Prone condition"
                  yield! same $"{line.Name} knocks Prone" (List.contains (Srd.KnocksProne line.Name) block.Traits) prone ]

        let count = match block.Multiattack with None -> "" | Some(Srd.AnyOf(2, _)) -> "two" | Some(Srd.AnyOf(3, _)) -> "three" | Some(Srd.Sequence lines) -> lines |> List.map (fun line -> $"one {line} attack") |> String.concat " and " | Some it -> string it
        let theirCount = Regex.Match(text, @"Multiattack\. .*? makes (two|three|one \w+ attack and one \w+ attack)").Groups[1].Value

        let gear =
            let theirs = Regex.Replace(section "Gear", @" \(.*?\)", "").Split(',', StringSplitOptions.TrimEntries ||| StringSplitOptions.RemoveEmptyEntries) |> Array.map (fun one -> if one.EndsWith "s" && one <> "Thieves' Tools" then one.TrimEnd 's' else one) |> Array.except [ "Holy Symbol"; "Wand"; "Thieves' Tools" ] |> Array.sort |> Array.toList
            let ours = block.Gear |> List.map (fun key -> match Srd.tryWeapon key, Srd.tryArmor key with | Some it, _ -> it.Name | _, Some it -> it.Name | _ -> key) |> List.sort
            same "gear" ours theirs

        let languages = Regex.Match(text, @"Languages (.*?) CR ").Groups[1].Value
        let mute = languages = "None" || languages.StartsWith "Understands"

        [ yield! same "AC" (string block.Ac) (Regex.Match(text, @" AC (\d+)").Groups[1].Value)
          yield! same "HP" $"{Srd.average block.Hp} ({dice block.Hp})" (Regex.Match(text, @" HP (\d+ \(.*?\))").Groups[1].Value)
          yield! ability "Str" Strength scores.Str
          yield! ability "Dex" Dexterity scores.Dex
          yield! ability "Con" Constitution scores.Con
          yield! ability "Int" Intelligence scores.Int
          yield! ability "Wis" Wisdom scores.Wis
          yield! ability "Cha" Charisma scores.Cha
          yield! same "skills" ourSkills theirSkills
          yield! gear
          yield! same "XP" (string block.Xp) (Regex.Match(text, @" CR \S+ \((?:XP )?([\d,]+)").Groups[1].Value.Replace(",", ""))
          yield! same "PB" $"+{bonus}" (Regex.Match(text, @"PB (\+\d)").Groups[1].Value)
          yield! same "vulnerable" (ourTypes (function Srd.Vulnerable it -> Some it | _ -> None)) (theirTypes "Vulnerabilities")
          yield! same "resists" (ourTypes (function Srd.Resists it -> Some it | _ -> None)) (theirTypes "Resistances")
          yield! same "immune" (ourTypes (function Srd.Immune it -> Some it | _ -> None)) (theirTypes "Immunities")
          yield! same "Pack Tactics" (List.contains Srd.PackTactics block.Traits) (text.Contains "Pack Tactics.")
          yield! same "Multiattack" count theirCount
          yield! same "talks" block.Talks (not mute)
          yield! attacks ]

let found = Srd.statBlocks |> List.collect (fun block -> differences block |> List.map (fun one -> $"{block.Key}: {one}"))
let notes, wrong = found |> List.partition _.Contains(": note, ")
notes |> List.iter (printfn "%s")
wrong |> List.iter (printfn "%s")
printfn $"{Srd.statBlocks.Length} blocks, {wrong.Length} differences, {notes.Length} notes"
