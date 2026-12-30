/// Whether a hero is awake is the log's to say, never a description's (#591): "unconscious and battered", written of one who
/// had 2 hit points left, went to every later request, and five pages kept him limp.
module RPGGen.Core.Awake

let private out = Cues.wholeWords [ "unconscious"; "comatose"; "lifeless"; "dead" ]

/// "No longer unconscious", "the unconscious Mira", "dead tired": not said of the hero themself, or not so.
let private otherwise =
    Cues.wholeWords
        [ @"(no longer|not|never|nearly|almost|half|the|an?|his|her|their)[ -](unconscious|comatose|lifeless|dead)"
          @"dead (tired|weight|calm|still|set|serious|silent)" ]

/// The text says that a party member is out cold, and the log has them awake.
let contradicts (world: World) (who: CharacterId) (text: string) =
    List.contains who world.Party
    && world.Characters.TryFind who
       |> Option.exists (fun hero -> hero.Life = Alive && not (hero.Conditions.ContainsKey Unconscious))
    && out.IsMatch(otherwise.Replace(text, " "))
