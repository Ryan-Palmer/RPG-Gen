/// Why the rules refused an act, in the words of the story (#400; shared with #392). The rules' own reasons are written for
/// the dice line and use game words; whoever writes the page reads these.
module RPGGen.Core.Refusals

open System.Text.RegularExpressions

let private pattern (text: string) = Regex(text, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// The reason of an order past a turn's one action and one Bonus Action (`Round`).
let isNoTime (reason: string) = reason = "one action per round" || reason = "one bonus action per round"

/// Each reason of the rules, by its form, and what it is in story words ("$1" is what the form caught). First match wins.
let private forms =
    [ @"^one (?:bonus )?action per round$", "there is no time for it"
      @"^the opponent is not here$", "the one it is meant for is not here"
      @"^the party leaves together.*$", "the others stay and fight, and nobody leaves alone"
      @"^the party yields together$", "the others fight on, and nobody gives up alone"
      @"^there is no such way out of here$", "there is no such way out"
      @"^there is no such foe here \((.+) is not hostile\)$", "$1 is not an enemy"
      @"^no attack is made: nobody here is its target.*$", "nobody it is meant for is here"
      @"^no such target$", "nobody it is meant for is here"
      @"^no such weapon$", "there is no such weapon at hand"
      @"^there is no resting in a fight$", "there is no rest in the middle of a fight"
      @"^not in the fight$", "they have no part in this fight"
      @"^it is aimed at no foe in the fight$", "there is no enemy for it"
      @"^(?:nobody is named .*|no foe is named|.+ needs a target)$", "it is meant for nobody"
      @"^down and unconscious.*$", "they lie unconscious"
      @"^dead$", "they are dead"
      @"^unable to act this round$", "they cannot move or act"
      @"^(.+) cannot act right now$", "$1 cannot move or act"
      @"^(.+) has none left$", "$1 has no strength left for it"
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
      @"^(.+) has no (.+) \(a level .*\)$", "$1 has no $2" ]
    |> List.map (fun (form, words) -> pattern form, words)

/// "no Rage is used: ..." and "no Bless is cast: ..." say what the turn's own words already say.
let private lead = pattern @"^no .+? is (?:used|cast): "

/// Words of the rules or of the code: a reason that still holds one (the model wrote it) is not for a page.
let private rulesWords =
    Cues.wholeWords
        [ "levels?"
          "rules?"
          "codes?"
          "turns?"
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

/// One reason in story words: a clause that can follow "because", with no full stop.
let private plainOne (reason: string) =
    let reason = lead.Replace(reason.Trim().TrimEnd('.'), "")

    match forms |> List.tryFind (fun (form, _) -> form.IsMatch reason) with
    | Some(form, words) -> form.Replace(reason, words)
    | None when reason = "" || rulesWords.IsMatch reason -> beyond
    | None when Regex.IsMatch(reason, "^(?:The|A|An|There|It|Nobody|No) ") ->
        string (System.Char.ToLowerInvariant reason[0]) + reason.Substring 1
    | None -> reason

/// A refusal's reason in story words; several reasons are joined by "and".
let plain (reason: string) =
    let reasons = lead.Replace(reason, "").Split("; ") |> Array.toList |> List.map plainOne |> List.distinct

    match reasons |> List.filter ((<>) beyond) with
    | [] -> beyond
    | told -> String.concat " and " told
