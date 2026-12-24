/// Why an act came to nothing, in words a story can use (#382, docs/design/refused-acts.md section 2). The log keeps the
/// rules' own reason; the writers are told this one. Shared by the turn page and the round page (#400).
module RPGGen.Core.Refusals

open System.Text.RegularExpressions

/// The act was aimed at nobody who is near: the hero may stand ready, and that is no failure.
let private nobodyNear (reason: string) =
    reason.StartsWith AttackChoice.NobodyMark
    || reason.StartsWith "there is no such foe here"
    || reason = "the opponent is not here"
    || reason = "no such target"
    || reason.EndsWith "has no one here to attack"

/// "no Second Wind is used: Bram has none left": the thing not used, and why.
let private (|NotUsed|_|) (reason: string) =
    let found = Regex.Match(reason, @"^no (.+?) is (?:used|cast): (.+)$", RegexOptions.Singleline)

    if found.Success then Some(found.Groups[1].Value, found.Groups[2].Value) else None

/// Why an act was refused.
type Why =
    /// Nobody it is meant for is close enough.
    | NobodyNear
    /// It cannot be done to or by this person, or here: what the hero carries has no bearing on it.
    | AboutSomeone of string
    /// It cannot be done, and why, in plain words.
    | Because of string

/// The rules' reason for refusing `actor`'s act, in plain words. A reason already plain ("Pip has no dagger") and one
/// the Interpreter wrote are kept.
let rec why (actor: Character) (reason: string) : Why =
    match reason with
    | NotUsed(name, cause) ->
        match why actor cause with
        | _ when cause = $"{actor.Name} has none left" ->
            Because $"{actor.Name} has no {name} left until they have rested"
        | _ when cause.EndsWith "spell slot left" ->
            Because $"{actor.Name} has no strength left to cast {name} until they have rested"
        | plain -> plain
    | reason when nobodyNear reason -> NobodyNear
    | "only the party acts on the player's word" -> AboutSomeone $"what {actor.Name} does is {actor.Name}'s own choice"
    | "there is no fight" -> AboutSomeone "there is no fight here for it"
    | reason when [ " is not here"; " is already dead"; " is dead"; ", a companion" ] |> List.exists reason.EndsWith ->
        AboutSomeone reason
    | reason ->
        let yet = Regex.Match(reason, @"^(.+) cannot cast (.+) yet \(a level \d+ spell\)$")

        if yet.Success then
            Because $"{yet.Groups[2].Value} is still beyond {yet.Groups[1].Value}'s skill"
        else
            Because(reason.TrimEnd '.')

let private pattern (text: string) = Regex(text, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// The reasons only a round gives, and the rules' others that hold game words, by their form: what each is in story words
/// ("$1" is what the form caught). First match wins.
let private forms =
    [ @"^one (?:bonus )?action per round$", "there is no time for it"
      @"^the party leaves together.*$", "the others stay and fight, and nobody leaves alone"
      @"^the party yields together$", "the others fight on, and nobody gives up alone"
      @"^there is no such foe here \((.+) is not hostile\)$", "$1 is not an enemy"
      @"^there is no resting in a fight$", "there is no rest in the middle of a fight"
      @"^not in the fight$", "they have no part in this fight"
      @"^it is aimed at no foe in the fight$", "there is no enemy for it"
      @"^(?:nobody is named .*|no foe is named|.+ needs a target)$", "it is meant for nobody"
      @"^down and unconscious.*$", "they lie unconscious"
      @"^dead$", "they are dead"
      @"^unable to act this round$", "they cannot move or act"
      @"^(.+) cannot act right now$", "$1 cannot move or act"
      @"^(.+) has only \d+ .+ left$", "$1 has too little strength left for it"
      @"^(.+) has no level \d+ spell slot left$", "$1 has no magic left for it"
      @"^(.+)'s pact slots are level \d+$", "$1 has no magic for it"
      @"^.+ needs a level \d+ spell slot or higher$", "it takes stronger magic"
      @"^(.+) does not know (.+?) \(knows:.*\)$", "$1 does not know $2"
      @"^.+ is not an SRD spell.*$", "there is no such magic"
      @"^there is no feature .*$", "it is beyond them"
      @"^(.+) cannot cast spells in armour.*$", "$1 cannot work magic in that armour"
      @"^(.+) cannot cast spells while raging$", "$1 is too lost in rage to work magic"
      @"^(.+) can affect at most \d+ here$", "$1 cannot reach so many"
      @"^(.+) cannot use .+ now \(.*\)$", "$1 cannot do that now"
      @"^the words ask for a spell other than .+$", "it is no magic they know"
      @"^a creature can have only one .+ at a time$", "nobody can be given that twice"
      @"^(.+) has no (.+) \(a level .*\)$", "$1 has no $2" ]
    |> List.map (fun (form, words) -> pattern form, words)

/// Words of the rules or of the code: a reason that still holds one (the model wrote it) is not for a page.
let private rulesWords =
    Cues.wholeWords
        [ "levels?"
          "rules?"
          "codes?"
          "rounds?"
          "actions?"
          "cantrips?"
          "slots?"
          "inventory"
          "sheets?"
          "SRD"
          "DC"
          "hit points"
          "HP"
          "game"
          "players?"
          "characters?"
          "orders?"
          "checks?"
          "conditions?"
          @"\d+" ]

/// What is said when no true reason can be told in story words.
let private beyond = "it is beyond them"

/// A reason that opens a sentence, made ready to follow "because".
let private following (reason: string) =
    if Regex.IsMatch(reason, "^(?:The|A|An|There|It|Nobody|No) ") then
        string (System.Char.ToLowerInvariant reason[0]) + reason.Substring 1
    else
        reason

let private clauseOne (actor: Character) (reason: string) =
    let bare =
        match reason with
        | NotUsed(_, cause) -> cause
        | _ -> reason

    match forms |> List.tryFind (fun (form, _) -> form.IsMatch bare) with
    | Some(form, words) -> form.Replace(bare, words)
    | None ->
        match why actor reason with
        | NobodyNear -> "nobody it is meant for is close enough"
        | AboutSomeone told -> following told
        | Because told when told = "" || rulesWords.IsMatch told -> beyond
        | Because told -> following told

/// A round's refusal in story words (#400): a clause that can follow "because", with no full stop. Several reasons are
/// joined by "and".
let clause (actor: Character) (reason: string) =
    let reasons =
        reason.Split "; "
        |> Array.toList
        |> List.map (fun one -> clauseOne actor (one.Trim().TrimEnd '.'))
        |> List.distinct

    match reasons |> List.filter ((<>) beyond) with
    | [] -> beyond
    | told -> String.concat " and " told

/// The reason of an order past a turn's one action and one Bonus Action (`Round`).
let isNoTime (reason: string) = reason = "one action per round" || reason = "one bonus action per round"

/// The spell or feature that a turn had no time for beside the act it was meant to go with (#405).
let noTimeFor (reason: string) =
    match reason with
    | NotUsed(name, cause) when isNoTime cause -> Some name
    | _ -> None
