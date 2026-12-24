/// Why an act came to nothing, in words a story can use (#382, docs/design/refused-acts.md section 2). The log keeps the
/// rules' own reason; the writers are told this one. Shared by the turn page and the round page (#400).
module RPGGen.Core.Refusals

open System.Text.RegularExpressions

/// The act was aimed at nobody who is near: the hero may stand ready, and that is no failure.
let private nobodyNear (reason: string) =
    reason.StartsWith "no attack is made: nobody here is its target"
    || reason.StartsWith "there is no such foe here"
    || Regex.IsMatch(reason, "^there is no .+ here to attack$")
    || reason = "no foe is named"
    || reason.StartsWith "nobody is named "
    || reason.EndsWith " needs a target"
    || reason = "the opponent is not here"
    || reason = "no such target"
    || reason.EndsWith "has no one here to attack"

/// "no Second Wind is used: Bram has none left": the thing not used, and why.
let private (|NotUsed|_|) (reason: string) =
    let found = Regex.Match(reason, @"^no (.+?) is (?:used|cast): (.+)$", RegexOptions.Singleline)

    if found.Success then Some(found.Groups[1].Value, found.Groups[2].Value) else None

/// "Bram cannot use Rage now (already in effect, or in heavy armour)": the rules' aside is not for the page.
let private withoutAside (reason: string) = Regex.Replace(reason.Trim().TrimEnd '.', @"\s*\([^()]*\)$", "")

/// The rules' reasons that are about the moment or the person, not about what the hero has.
let private ofTheMoment =
    [ " is not here"
      " is already dead"
      " is dead"
      ", a companion"
      " is not hurt"
      "the dead cannot be called back" ]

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
    | reason when ofTheMoment |> List.exists reason.EndsWith -> AboutSomeone reason
    | reason when reason.StartsWith "the party cannot take another long rest yet" ->
        AboutSomeone "they have rested too lately to rest so long again"
    | reason ->
        let yet = Regex.Match(reason, @"^(.+) cannot cast (.+) yet \(a level \d+ spell\)$")
        let jump = Regex.Match(reason, "^(.+) cannot jump (.+); no roll stretches a jump that far$")

        if yet.Success then
            Because $"{yet.Groups[2].Value} is still beyond {yet.Groups[1].Value}'s skill"
        elif jump.Success then
            AboutSomeone $"{jump.Groups[2].Value} is further than {jump.Groups[1].Value} can jump"
        else
            match withoutAside reason with
            | "" -> AboutSomeone "it cannot be done here"
            | plain -> Because plain
