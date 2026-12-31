/// Why an act was refused, as the players read it under the page's ✕ (docs/design/no-thoughts.md).
module RPGGen.Core.Refusals

open System.Text.RegularExpressions

/// Said in place of the Interpreter's own reasoning.
let unclear = "the rules do not allow this as it was written"

let private spells = Spells.spells |> List.map (_.Name >> Regex.Escape) |> String.concat "|"

/// The sentences that code writes for an act which it refuses before the dice, about somebody whose name is one of `names`. A new
/// one belongs here (and in `NoThoughtsTests`), else the players read `unclear`.
let private ours (names: string list) =
    let who = names |> List.map Regex.Escape |> String.concat "|" |> sprintf "(%s)"
    let words = @"[^\s.;,:]+( [^\s.;,:]+){0,5}"

    [ Regex.Escape Commands.onlyTheParty
      Regex.Escape Mechanics.noScrolls
      // `Mundane`, `Objects`
      $"only magic could do that, and {who} casts no spell for it"
      $"{who} has no {words}"
      // `Targets`, `AttackChoice` (without the act, in the Interpreter's words), `NotHere`
      $"there is no {words} here to attack"
      "no attack is made: nobody here is its target"
      // `CastChoice.onNobody`
      $"there is nobody here yet to cast ({spells}) on"
      $"{who} is not here"
      // `RestBeside`, `Jumps`
      @"nobody can rest with .{1,60} here, ready to attack: no rest is taken and only minutes pass"
      $@"{who} cannot jump \d+ feet (up|across); no roll stretches a jump that far"
      // `Spellcasting.unknownReason`
      $"{who} casts no spells"
      $@"{who} cannot cast ({spells}) yet \(a level \d spell\)"
      $"{who} does not know ({spells})" ]
    |> String.concat "|"
    |> fun sentences -> Regex($"^({sentences})$", RegexOptions.CultureInvariant)

/// A refusal of code's without the act in the Interpreter's words that `Cues.nobodyMeant` puts behind it.
let private withoutAct (reason: string) =
    Regex.Replace(reason, @"(nobody here is its target) \(.*\)", "$1", RegexOptions.Singleline)

/// The reason of an `Impossible` act for the players: code's own sentence, or `unclear` for the Interpreter's words.
let forPlayers (names: string list) (reason: string) =
    let bare = withoutAct reason

    if (ours names).IsMatch bare || Leaving.tellsWhoStayed bare then bare else unclear

/// The rolls as the players read them, live and on the page: a refusal that is an act's own reason in the words that are for them.
/// The page keeps what was written, for the DM screen and the storyteller.
let told (world: World) (actions: PlannedAction list) (rolls: RollResult list) =
    let names = world.Characters |> Map.toList |> List.map (fun (_, person) -> person.Name)

    rolls
    |> List.map (function
        | Refused(who, reason) when
            actions |> List.exists (fun action -> action.Actor = who && action.Kind = Impossible reason)
            ->
            Refused(who, forPlayers names reason)
        | Refused(who, reason) -> Refused(who, withoutAct reason)
        | roll -> roll)
