/// Why an act was refused, as the players read it under the page's ✕ (docs/design/no-thoughts.md).
module RPGGen.Core.Refusals

open System.Text.RegularExpressions

/// Said in place of the Interpreter's own reasoning.
let unclear = "the rules do not allow this as it was written"

let private spells = Spells.spells |> List.map (_.Name >> Regex.Escape) |> String.concat "|"

/// The sentences that code writes for an act which it refuses before the dice. A new one belongs here (and in `RefusalsTests`), else
/// the players read `unclear`.
let private ours =
    [ Regex.Escape Commands.onlyTheParty
      // `Mundane`, `Objects`
      @"only magic could do that, and .{1,60} has no spell for it"
      @"[^.;,:]{1,60} has no [^.;,:]{1,60}"
      // `Targets`, `AttackChoice` (without the act, in the Interpreter's words), `NotHere`
      @"there is no .{1,60} here to attack"
      @"no attack is made: nobody here is its target"
      @"[^.;,:]{1,60} is not here"
      // `RestBeside`, `Jumps`
      @"nobody can rest with .{1,60} here, ready to attack: no rest is taken and only minutes pass"
      @"[^.;,:]{1,60} cannot jump \d+ feet (up|across); no roll stretches a jump that far"
      // `Spellcasting.unknownReason`
      @"[^.;,:]{1,60} casts no spells"
      @"[^.;,:]{1,60} cannot cast [^.;,:()]{1,40} yet \(a level \d spell\)"
      $@"[^.;,:]{{1,60}} does not know ({spells})" ]
    |> String.concat "|"
    |> fun sentences -> Regex($"^({sentences})$", RegexOptions.CultureInvariant)

/// The reason of an `Impossible` act for the players: code's own sentence, or `unclear` for the Interpreter's words. The page keeps
/// what was written, for the DM screen and the storyteller.
let forPlayers (reason: string) =
    let bare =
        Regex.Replace(reason, @"^(no attack is made: nobody here is its target) \(.*\)$", "$1", RegexOptions.Singleline)

    if ours.IsMatch bare || Leaving.tellsWhoStayed bare then bare else unclear
