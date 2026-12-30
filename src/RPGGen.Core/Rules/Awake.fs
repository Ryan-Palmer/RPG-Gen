/// Whether a hero is awake is the log's to say, never a description's (#591): "unconscious and battered", written of one who
/// had 2 hit points left, went to every later request, and five pages kept him limp.
module RPGGen.Core.Awake

open System.Text.RegularExpressions

/// Said of the hero themself: the text begins with it, or "is", "lies", "now", "and"... stands before it. "Dead" only as the
/// first word ("Dead", not "dead tired" or "holding two dead rats").
let private out =
    Regex(
        @"(^\W*|\b(is|lies|lying|now|still|remains|and)\W+)(unconscious|comatose)\b(?! (until|no more|when|for a))|^\W*((is|now)\W+)?dead(?=\W*$|[,.;])",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Words that take it back.
let private back =
    Cues.wholeWords [ "awake"; "conscious"; "no longer"; "woken?"; "wakes"; "recover(s|ed|ing)?" ]

/// The text says that a party member is out cold, and the log has them awake. One that names another member may mean them.
let contradicts (world: World) (who: CharacterId) (text: string) =
    let namesAnother =
        world.Party
        |> List.exists (fun other ->
            other <> who && Cues.namesSomeone world.Characters[other].Name (Id.character other) text)

    List.contains who world.Party
    && world.Characters.TryFind who
       |> Option.exists (fun hero -> hero.Life = Alive && not (hero.Conditions.ContainsKey Unconscious))
    && out.IsMatch text
    && not (back.IsMatch text)
    && not namesAnother
