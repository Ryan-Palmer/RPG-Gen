/// When a page off a fight tells of a wound that a hero still carries (#528, docs/design/bad-wounds.md): the state has it
/// only as a number, and the storyteller may not write numbers.
module RPGGen.Core.BadWounds

/// A quarter of their hit points or less, and still able to act.
let private isBad (hero: Character) = Sheet.canAct hero && hero.Hp.Current * 4 <= hero.Hp.Max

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

/// The hero whose wound this page tells: the worst off, and nobody in their place when it is not their page, so that two hurt
/// heroes are not told of twice as often. `pages`: the pages before; `events` and `after`: this page's. Never asked on a round page.
let toTell (pages: Page list) (events: Event list) (after: World) : Character option =
    let sinceHurt (hero: Character) =
        pages
        |> List.rev
        |> List.takeWhile (fun page -> not (touch hero.Id page.Events))
        |> List.filter (fun page -> page.Round.IsNone && page.Number > 0)
        |> List.length

    after.Party
    |> List.choose after.Characters.TryFind
    |> List.filter isBad
    |> List.sortBy (fun hero -> float hero.Hp.Current / float hero.Hp.Max)
    |> List.tryHead
    |> Option.filter (fun hero -> not (touch hero.Id events) && isDue (sinceHurt hero + 1))
