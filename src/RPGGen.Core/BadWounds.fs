/// The hurt that a hero still carries, told on a later page in one sentence of code's own (#528, docs/design/bad-wounds.md
/// section 8): the writers have it only as a number, and no page speaks of it. It is a feeling and changes nothing.
module RPGGen.Core.BadWounds

open System.Text.RegularExpressions
open RPGGen.Core.Tables

/// Below half their hit points, and still able to act.
let private isBad (hero: Character) = Sheet.canAct hero && hero.Hp.Current * 2 < hero.Hp.Max

/// Whether these events hurt or healed the hero: that page tells of it by itself, and a cure must stand.
let private touch (who: CharacterId) (events: Event list) =
    events
    |> List.exists (function
        | Damaged(hurt, amount, _, _, _) -> hurt = who && amount > 0
        | Healed(healed, amount, _) -> healed = who && amount > 0
        | LifeChanged(changed, _) -> changed = who
        | _ -> false)

/// The first two pages after the hurt, then every fifth.
let private isDue (page: int) = page <= 2 || page % 5 = 1

/// The player speaks of it already, so the page answers them.
let private spoken =
    Cues.wholeWords
        [ @"wound\w*"
          @"hurt\w*"
          @"injur\w*"
          @"bandag\w*"
          @"heal\w*"
          @"cur(?:e|es|ing)"
          @"pain\w*"
          @"ach(?:e|es|ing)"
          @"ble(?:ed|eds|eding|d)"
          "blood"
          @"burns?"
          @"bruis\w*"
          @"rest(?:s|ing)?"
          @"sleep\w*"
          @"potions?"
          "lay on hands" ]

/// What the hero carries: the kind of harm that has cost the most since they were last whole. None when the log has none.
let private carried (hero: Character) (pages: Page list) =
    pages
    |> List.collect Evolve.pageEvents
    |> List.fold
        (fun harms event ->
            match event with
            | Damaged(who, amount, kind, _, _) when who = hero.Id && amount > 0 -> (kind, amount) :: harms
            | Healed(who, _, hp) when who = hero.Id && hp.Current >= hp.Max -> []
            | _ -> harms)
        []
    |> List.groupBy fst
    |> List.map (fun (kind, harms) -> kind, harms |> List.sumBy snd)
    |> function
        | [] -> None
        | harms -> harms |> List.maxBy snd |> fst |> Some

/// The sentences for this kind of harm, their `{hurt}` filled.
let private rows (kind: DamageType) =
    let named (word: string) = Wounds.hurt |> List.map _.Replace("{hurt}", word)

    match kind with
    | Slashing
    | Piercing -> named "wound"
    | Bludgeoning
    | Force
    | Thunder -> named "bruises"
    | Fire
    | Acid
    | Lightning
    | Radiant -> named "burns"
    | Cold
    | Necrotic
    | Poison
    | Psychic -> Wounds.ill

let private filled (name: string) (row: string) =
    let sentence = row.Replace("{who}", name)
    string (System.Char.ToUpperInvariant sentence[0]) + sentence[1..]

/// The hero whose hurt this page tells: the worst off, and nobody in their place when it is not their page, so that two hurt
/// heroes are not told of twice as often.
let private toTell (pages: Page list) (input: string) (events: Event list) (after: World) =
    let sinceHurt (hero: Character) =
        pages
        |> List.rev
        |> List.takeWhile (fun page -> not (touch hero.Id (Evolve.pageEvents page)))
        |> List.filter (fun page -> page.Round.IsNone && page.Number > 0)
        |> List.length

    after.Party
    |> List.choose after.Characters.TryFind
    |> List.filter isBad
    |> List.sortBy (fun hero -> float hero.Hp.Current / float hero.Hp.Max)
    |> List.tryHead
    |> Option.filter (fun hero ->
        not (touch hero.Id events) && isDue (sinceHurt hero + 1) && not (spoken.IsMatch input))

/// The sentence that stands above this page's text, if one is due. `pages`: the pages before; `input`: the player's words;
/// `events` and `after`: this page's. Never asked on a round page. No sentence comes twice in a story until every other of
/// its row has been told, whoever it was of; `seed` says where the story begins.
let line (seed: uint64) (pages: Page list) (input: string) (events: Event list) (after: World) : string option =
    toTell pages input events after
    |> Option.bind (fun hero ->
        carried hero pages
        |> Option.map (fun kind ->
            let rows = rows kind
            let first = int (seed % uint64 rows.Length)
            let names = after.Party |> List.choose after.Characters.TryFind |> List.map _.Name

            let lastTold (row: string) =
                pages
                |> List.tryFindIndexBack (fun page ->
                    names |> List.exists (fun name -> page.Narration.StartsWith(filled name row + "\n")))
                |> Option.defaultValue -1

            List.skip first rows @ List.truncate first rows |> List.minBy lastTold |> filled hero.Name))
