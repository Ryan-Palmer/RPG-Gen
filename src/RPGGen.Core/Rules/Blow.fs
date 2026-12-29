/// A `Damage` that is somebody's blow (#578, docs/design/foe-blow.md). With no fight on, a blow has no attack roll, so it may not
/// hurt a hero: `Damage` is for hazards. Read from the Resolver's own reason, never from the player's words.
module RPGGen.Core.Blow

open System.Text.RegularExpressions

/// What hurts by itself, whoever set it or caused it. A real hazard refused costs more than a blow let through.
let private byItself =
    Cues.wholeWords
        [ @"\w*traps?"
          "snares?"
          @"trip ?wires?"
          "rigged"
          "mechanisms?"
          @"f[ae]ll\w*"
          @"slip\w*"
          @"slid\w*"
          @"trip\w*"
          @"stumbl\w*"
          @"tumbl\w*" ]

let private strikes =
    Cues.wholeWords
        [ "attacks?"
          "strikes?"
          "blows?"
          "hits?"
          "punch"
          "kick"
          "slash"
          "stab"
          "thrust"
          "swing"
          "shot"
          "bite" ]

/// Words that are also said of the cold, or of a wall that somebody meets: these tell a blow only beside a name.
let private bodily = set [ "bite"; "claw"; "slam"; "hands"; "strike" ]

/// What a reason calls this weapon: a Light Crossbow is "crossbow", a Shortbow may be its arrow.
let private called (attack: AttackProfile) =
    let word = attack.Name.ToLowerInvariant().Split ' ' |> Array.last

    if bodily.Contains word then []
    elif word.EndsWith "bow" && not (word.EndsWith "crossbow") then [ word; "arrows?" ]
    else [ word ]

/// Whether the reason tells a blow by this person: their weapon, or their name with a word for a blow.
let private isBy (reason: string) (person: Character) =
    let weapons = person.Attacks |> List.collect called

    // "Leader's" is said of the Leader of The Black Sledge.
    let owners =
        Pacing.words person.Name
        |> Seq.filter (fun word -> word.Length > 3)
        |> Seq.map (fun word -> Regex.Escape word + "['’]s")
        |> Seq.toList

    (not weapons.IsEmpty && (Cues.wholeWords weapons).IsMatch reason)
    || (strikes.IsMatch reason && (Cues.wholeWords (Regex.Escape person.Name :: owners)).IsMatch reason)

/// Who struck, if this `Damage` to a hero with no fight on is a blow by somebody there who can act.
let striker (world: World) (who: CharacterId) (reason: string) (damageType: DamageType) : Character option =
    let isPhysical =
        match damageType with
        | Bludgeoning
        | Piercing
        | Slashing -> true
        | _ -> false

    if
        world.Combat.IsSome
        || not (List.contains who world.Party)
        || not isPhysical
        || byItself.IsMatch reason
    then
        None
    else
        World.present world
        |> List.tryFind (fun person ->
            not (List.contains person.Id world.Party) && Sheet.canAct person && isBy reason person)
