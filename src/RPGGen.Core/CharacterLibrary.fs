/// The character library (#330, docs/design/character-library.md): characters kept outside the stories, one file each. A
/// file holds what the new-story form sends for a hero, so the rules for a new character check it like any other, and
/// nothing earned in a story (level, gear, coin) is in it.
module RPGGen.Core.CharacterLibrary

/// What a kept portrait was drawn from: it is this character's picture only while they look so, in that style.
type Likeness =
    {
        Look: string
        /// None in a file kept before #341, or from a story before #311: then any pronouns keep the face.
        Pronouns: Pronouns option
        ArtStyle: string
    }

/// Is a picture drawn from `drawn` still of someone with this look and these pronouns?
let still (look: string) (pronouns: Pronouns option) (drawn: Likeness) =
    drawn.Look = look && (drawn.Pronouns.IsNone || drawn.Pronouns = pronouns)

type LibraryCharacter =
    {
        Hero: Creation.PcChoice
        /// How they talk, for when they are somebody the party meets (#331). A hero's story does not read it.
        Talk: string option
        /// None: no portrait is kept beside the file.
        Portrait: Likeness option
    }

/// Scores as the form makes them: the Standard Array placed, a +2 and a +1. Scores that no such choice gives are laid
/// out in their own order instead, the highest first, with the +2 and the +1 on the two highest.
let apart (scores: AbilityScores) : AbilityScores * Ability * Ability =
    let abilities = [ Strength; Dexterity; Constitution; Intelligence; Wisdom; Charisma ]

    let values (scores: AbilityScores) = abilities |> List.map (Sheet.score scores)

    let exact =
        List.allPairs abilities abilities
        |> List.filter (fun (plus2, plus1) -> plus2 <> plus1)
        |> List.tryPick (fun (plus2, plus1) ->
            let placed = scores |> Creation.increase plus2 -2 |> Creation.increase plus1 -1

            if List.sort (values placed) = List.sort Creation.standardArray then
                Some(placed, plus2, plus1)
            else
                None)

    match exact with
    | Some choice -> choice
    | None ->
        let order = abilities |> List.sortByDescending (Sheet.score scores)

        let placed =
            List.zip order Creation.standardArray
            |> List.fold
                (fun placed (ability, value) -> Creation.increase ability (value - Sheet.score placed ability) placed)
                scores

        placed, order[0], order[1]

/// A party member as the library keeps them: who they are, how they look, their class, scores and skills. None for
/// someone with no class.
let fromStory (character: Character) : LibraryCharacter option =
    character.Class
    |> Option.bind Srd.tryClass
    |> Option.map (fun classData ->
        let array, plus2, plus1 = apart character.Abilities

        let skills =
            character.SkillProficiencies
            |> Set.toList
            |> List.filter (fun skill -> List.contains skill classData.SkillChoices)
            |> List.truncate classData.SkillCount

        { Hero =
            { Name = character.Name
              Pronouns = character.Pronouns // None from a story older than #311: the form asks
              Concept = character.Concept
              Looks = character.Visual
              Class = classData.Key
              Array = array
              Plus2 = plus2
              Plus1 = plus1
              Skills = skills
              Expertise =
                skills
                |> List.filter character.Expertise.Contains
                |> List.truncate (Creation.expertiseCount classData.Key) }
          Talk = None
          Portrait = None })

/// Every reason the rules for a new character, or the form's limits, refuse them.
let problems (character: LibraryCharacter) : string list =
    let hero =
        match Creation.pc character.Hero with
        | Error reasons -> reasons
        | Ok spec ->
            match Setup.newPc Evolve.empty spec (LocationId "start") with
            | Ok _ -> []
            | Error reasons -> reasons

    let talk = character.Talk |> Option.defaultValue ""

    hero
    @ (if talk.Length > Creation.maxLine then
           [ $"how they talk is longer than {Creation.maxLine} characters" ]
       else
           [])

/// What the file of a character breaks. Pronouns not chosen yet (a file or a story older than #311) are no fault in it:
/// the form they are brought into asks for them.
let faults (character: LibraryCharacter) : string list =
    problems
        { character with
            Hero =
                { character.Hero with
                    Pronouns = character.Hero.Pronouns |> Option.orElse (Some Pronouns.They) } }
