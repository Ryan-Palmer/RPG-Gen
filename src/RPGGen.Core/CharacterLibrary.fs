/// The character library (#330, docs/design/character-library.md): characters kept outside the stories, one file each. A
/// file holds what the new-story form sends for a hero, so the rules for a new character check it like any other, and
/// nothing earned in a story (level, gear, coin) is in it.
module RPGGen.Core.CharacterLibrary

open System

/// What a kept portrait was drawn from: it is this character's picture only while they look so, in that style.
type Likeness =
    {
        Look: string
        /// None in a file kept before #341, or from a story before #311: then any pronouns keep the face.
        Pronouns: Pronouns option
        ArtStyle: string
    }

/// Is a picture drawn from `drawn` still of someone with this look and these pronouns? White space makes no other look: a
/// form saves a look on one line (#594), and a picture may be older than that.
let still (look: string) (pronouns: Pronouns option) (drawn: Likeness) =
    Text.oneLine drawn.Look = Text.oneLine look && (drawn.Pronouns.IsNone || drawn.Pronouns = pronouns)

/// Where somebody is from (#640), written by hand in their file: what puts them among the people of a land.
type Origin =
    {
        /// May name several places: "Town, Region".
        Home: string
        Work: string option
        /// The year they died, where one is known.
        Died: int option
    }

type LibraryCharacter =
    {
        Hero: Creation.PcChoice
        /// How they talk, for when they are somebody the party meets (`people`). A hero's story does not read it.
        Talk: string option
        /// How they sound (#654): with these words they have a voice of their own, also as a hero. None: as everybody else.
        Voice: string option
        /// Some true: somebody to meet (#635), who may turn up in a tale and is never offered as a hero. Else a hero to play, who may do both.
        Meet: bool option
        /// None: no portrait is kept beside the file.
        Portrait: Likeness option
        /// None: they belong to no land.
        From: Origin option
    }

let isToMeet (character: LibraryCharacter) = character.Meet = Some true

/// Somebody to meet may have no class of their own (""): then their scores and skills say nothing.
let hasNoSheet (character: LibraryCharacter) = isToMeet character && String.IsNullOrWhiteSpace character.Hero.Class

/// The character with any sound sheet: what is left to check, and to draw, of somebody who has none.
let withSomeSheet (hero: Creation.PcChoice) : Creation.PcChoice =
    let fighter = Srd.classes |> List.find (fun data -> data.Key = "fighter")

    { hero with
        Class = fighter.Key
        Array = Creation.suggested fighter.Key |> Option.defaultValue hero.Array
        Plus2 = Strength
        Plus1 = Constitution
        Skills = List.truncate fighter.SkillCount fighter.SkillChoices
        Expertise = [] }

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
        // What their levels added was earned in the story (#600).
        let own =
            character.Improved
            |> Option.defaultValue []
            |> List.fold (fun scores ability -> Creation.increase ability -1 scores) character.Abilities

        let array, plus2, plus1 = apart own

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
          Voice = None
          Meet = None
          Portrait = None
          From = None })

/// Every reason the rules for a new character, or the form's limits, refuse them.
let problems (character: LibraryCharacter) : string list =
    let hero =
        match Creation.pc (if hasNoSheet character then withSomeSheet character.Hero else character.Hero) with
        | Error reasons -> reasons
        | Ok spec ->
            match Setup.newPc Evolve.empty spec (LocationId "start") with
            | Ok _ -> []
            | Error reasons -> reasons

    let tooLong (what: string) (words: string option) =
        if (words |> Option.defaultValue "").Length > Creation.maxLine then
            [ $"{what} is longer than {Creation.maxLine} characters" ]
        else
            []

    hero @ tooLong "how they talk" character.Talk @ tooLong "how they sound" character.Voice

/// What the file of a character breaks. Pronouns not chosen yet (a file or a story older than #311) are no fault in it:
/// the form they are brought into asks for them.
let faults (character: LibraryCharacter) : string list =
    problems
        { character with
            Hero =
                { character.Hero with
                    Pronouns = character.Hero.Pronouns |> Option.orElse (Some Pronouns.They) } }

/// Somebody of the library as a story holds them (#331): every field on one line, so a file cannot add lines to a request.
let asGiven (character: LibraryCharacter) : GivenPerson =
    let hero = character.Hero

    let concept =
        match Text.oneLine hero.Concept with
        | "" -> "an adventurer"
        | words -> words.TrimEnd '.'

    { Name = Text.oneLine hero.Name
      Pronouns = hero.Pronouns
      Role = if hasNoSheet character then concept else $"{concept} (a {hero.Class})"
      Look = Some(Text.oneLine hero.Looks)
      Talk = character.Talk |> Option.map Text.oneLine |> Option.filter ((<>) "")
      Sheet =
        match Creation.pc hero with
        | Ok spec ->
            Some
                { Class = spec.Class
                  Abilities = spec.Abilities
                  Skills = spec.Skills
                  Expertise = spec.Expertise }
        // No class of their own, or refused below with the reasons.
        | Error _ -> None }

/// The ones the player picked as people of a new story (#331), copied from their files: each has every field on one line, so
/// a file cannot add lines to a request. Or every reason they cannot be: no more than a brief's people, all with sound
/// files, and nobody with a name that is `taken` (the start place, the brief's places), nor the name or the first
/// name of one of the `others` (the party, the brief's people) or of another picked: "Tamsin looks" would be either (#594).
let people
    (others: string list)
    (taken: string list)
    (picked: LibraryCharacter list)
    : Result<GivenPerson list, string list> =
    let given = picked |> List.map asGiven

    let reasons =
        [ if picked.Length > Brief.maxPeople then
              $"at most {Brief.maxPeople} from the library may turn up"
          for one in picked do
              for problem in problems one do
                  $"mend {one.Hero.Name} in the character library first: {problem}"
          for index, one in List.indexed given do
              let others = others @ (given |> List.truncate index |> List.map _.Name)

              if
                  (taken @ others)
                  // As ids, which their portrait goes by: "Zoë" and "Zoé" are one.
                  |> List.exists (fun name -> Slug.ofName name = Slug.ofName one.Name || Slug.samePlace name one.Name)
              then
                  $"{one.Name} is in this tale already: choose one of them"
              elif others |> List.exists (Creation.isCalledAs one.Name) then
                  $"somebody other than {one.Name}: one in this tale has the same first name already" ]

    if reasons.IsEmpty then Ok given else Error reasons
