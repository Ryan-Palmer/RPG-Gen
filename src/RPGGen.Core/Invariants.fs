/// Things that must always be true of a world, checked by the property tests and by every eval run.
module RPGGen.Core.Invariants

[<TailCall>]
let rec private noLoop (world: World) (id: ItemId) (seen: Set<ItemId>) =
    if seen.Contains id then
        false
    else
        match world.Items.TryFind id with
        | Some { Holder = InContainer parent } -> noLoop world parent (seen.Add id)
        | _ -> true

/// Broken invariants of `world`, given the world `before` it (for "nothing removed" and "the dead stay dead").
let check (before: World) (world: World) : string list =
    [ // Side quests (#227): each is of a taken hook and a real quest, and the one served is not over.
      for side in world.Sides do
          if
              not (world.Quests.ContainsKey side.Quest)
              || not (world.Hooks |> List.exists (fun hook -> hook.Key = side.Hook && hook.Taken.IsSome))
          then
              $"side quest {side.Key} has no quest or no taken hook"
      if world.Serving.IsSome && (World.servedSide world).IsNone then
          "the story serves a side quest that is over"
      for id in world.Party do
          match world.Characters.TryFind id with
          | Some character when character.Location <> world.PartyLocation -> $"{character.Name} is not with the party"
          | None -> $"party member {Id.character id} is missing"
          | _ -> ()
      for character in world.Characters.Values do
          if not (character.Hp.Current >= 0 && character.Hp.Current <= character.Hp.Max && character.Hp.Temp >= 0) then
              $"{character.Name} HP {character.Hp}"

          if character.Exhaustion < 0 || character.Exhaustion > 6 then
              $"{character.Name} exhaustion {character.Exhaustion}"

          if character.Purse < 0 then
              $"{character.Name} purse {character.Purse}"

          if not (world.Locations.ContainsKey character.Location) then
              $"{character.Name} is nowhere"

          if (character.Life = Down) <> (character.Hp.Current = 0 && character.Life <> Dead) then
              $"{character.Name} down/HP mismatch {character.Life} {character.Hp}"
          // Down means unconscious until healed: no expiry, or the clock would wake them at 0 HP (#82).
          if character.Life = Down && character.Conditions.TryFind Unconscious <> Some None then
              $"{character.Name} is down but not unconscious until healed"
          // SRD 5.2.1 Unconscious: a downed PC is Prone too, and Decide refuses to stand them up (#94).
          if character.Life = Down && not (character.Conditions.ContainsKey Prone) then
              $"{character.Name} is down but not Prone"
          // Death saves (#26): only a downed party member has a tally, each count 0-3, and three failures is death.
          match character.DeathSaves with
          | None -> ()
          | Some _ when character.Kind <> PlayerCharacter || character.Life <> Down ->
              $"death saves for {character.Name}, who is not a downed party member"
          | Some tally when tally.Successes < 0 || tally.Successes > 3 || tally.Failures < 0 || tally.Failures > 2 ->
              $"{character.Name} death saves {tally.Successes}/{tally.Failures}"
          | Some _ -> ()

          for itemId in character.Equipped do
              match world.Items.TryFind itemId with
              | Some item when item.Tags.Contains "destroyed" ->
                  $"{character.Name} equips {item.Name}, which is destroyed"
              | Some item when item.Holder = HeldBy character.Id -> ()
              | _ -> $"{character.Name} equips {Id.item itemId} without holding it"
          // A PC's AC is derived from their equipment (NPCs keep their stat block's).
          if character.Kind = PlayerCharacter && character.ArmorClass <> Sheet.armorClass world character then
              $"{character.Name} AC {character.ArmorClass}, equipment gives {Sheet.armorClass world character}"
          // Spellcasting (#24): pools stay in 0..Max; Concentration is on one known Concentration spell, by someone
          // who can act (SRD 5.2.1: it ends on Incapacitated or death).
          for KeyValue(name, pool) in character.Resources do
              if pool.Current < 0 || pool.Current > pool.Max then
                  $"{character.Name} {name} {pool.Current}/{pool.Max}"

          match character.Concentration with
          | None -> ()
          | Some held ->
              if not (Spells.tryFind held.Spell |> Option.exists _.Concentration) then
                  $"{character.Name} concentrates on {held.Spell}, not a Concentration spell"

              if not (character.Spells |> Option.exists _.Contains(held.Spell)) then
                  $"{character.Name} concentrates on {held.Spell}, which they do not know"

              if not (Sheet.canAct character) then
                  $"{character.Name} concentrates but cannot act"

              for hold in held.Holds do
                  if
                      not (world.Characters.TryFind hold.Bearer |> Option.exists _.Conditions.ContainsKey(hold.Effect))
                  then
                      $"{character.Name}'s {held.Spell} holds {hold.Effect} on {Id.character hold.Bearer}, who is not"
          // Class features (#27): one of each kind in effect; a Rage only while its bearer can act and wears no Heavy
          // armour (SRD 5.2.1: it ends early on either); a Bardic die is one of the table's dice.
          let active = Active.all character

          if
              (active |> List.distinctBy (fun held -> Active.tryFind held.Feature character)).Length
              <> active.Length
          then
              $"{character.Name} has two features of one kind in effect"

          if Sheet.raging character then
              if not (Sheet.canAct character) then
                  $"{character.Name} rages but cannot act"

              if
                  Sheet.bodyArmor world character
                  |> Option.exists (fun armor -> armor.Category = Srd.ArmorCategory.Heavy)
              then
                  $"{character.Name} rages in heavy armour"

          for held in active do
              match held.Feature with
              | Inspired(sides, _) when not (List.contains sides [ 6; 8; 10; 12 ]) ->
                  $"{character.Name} holds a d{sides} Bardic die"
              | _ -> ()
      for item in world.Items.Values do
          let holderExists =
              match item.Holder with
              | InLocation locationId -> world.Locations.ContainsKey locationId
              | HeldBy characterId -> world.Characters.ContainsKey characterId
              | InContainer containerId -> world.Items.ContainsKey containerId

          if not holderExists then
              $"{item.Name} has a missing holder"

          if not (noLoop world item.Id Set.empty) then
              $"{item.Name} is in a container loop"

          if item.Quantity < 1 then
              $"{item.Name} quantity {item.Quantity}"

          // A live item inside a destroyed container would vanish from every prompt.
          match item.Holder with
          | InContainer containerId when
              not (item.Tags.Contains "destroyed")
              && world.Items.TryFind containerId |> Option.exists _.Tags.Contains("destroyed")
              ->
              $"{item.Name} is inside a destroyed container"
          | _ -> ()
      for KeyValue(id, character) in before.Characters do
          match world.Characters.TryFind id with
          | None -> $"{character.Name} was removed"
          | Some now when character.Life = Dead && now.Life <> Dead -> $"{character.Name} came back from the dead"
          | _ -> ()
      for id in
          Seq.concat
              [ world.Characters.Keys |> Seq.map Id.character
                world.Items.Keys |> Seq.map Id.item
                world.Locations.Keys |> Seq.map Id.location ] do
          if not (Slug.isValid id) then
              $"bad id {id}"
      // Ids are unique across kinds: one string names one thing (Destination and EntityRef rely on it).
      for shared, count in
          Seq.concat
              [ world.Characters.Keys |> Seq.map Id.character
                world.Items.Keys |> Seq.map Id.item
                world.Locations.Keys |> Seq.map Id.location
                world.Quests.Keys |> Seq.map Id.quest
                world.Factions.Keys |> Seq.map Id.faction ]
          |> Seq.countBy id do
          if count > 1 then
              $"id {shared} names {count} things"
      // The party changes only by companions who join and leave (#224): the story's own characters stay, in order. (A
      // world with no party yet is a story's setup.)
      let own (world: World) =
          world.Party |> List.filter (fun id -> world.Characters.TryFind id |> Option.forall _.Joined.IsNone)

      if not (List.isEmpty before.Party) && own world <> own before then
          "the party's own characters changed"

      for id in before.Party do
          match world.Characters.TryFind id with
          | Some gone when not (List.contains id world.Party) && gone.Life = Down ->
              $"{gone.Name} left the party while Down"
          | _ -> ()

      // The party is the player characters, no more and no fewer: every rule reads one or the other.
      if List.distinct world.Party <> world.Party then
          "someone is in the party twice"

      for character in world.Characters.Values do
          if (character.Kind = PlayerCharacter) <> List.contains character.Id world.Party then
              $"{character.Name} is a {character.Kind}, but the party says otherwise"
          // Without the party they wait for it, or nobody would ever find them again (#582).
          if
              character.Life <> Dead
              && World.isAway world character
              && not (world.Waiting.ContainsKey character.Id)
          then
              $"{character.Name} is a companion, and neither with the party nor waiting for it"
          // The ropes and the condition go together (docs/design/bound.md).
          if
              world.Bound.ContainsKey character.Id
              && character.Life = Alive
              && not (World.isBound world character)
          then
              $"{character.Name} is the party's prisoner, and nothing ties them"
          // A member of the party has a class, or is an animal with its stat block (#319).
          if character.Kind = PlayerCharacter && character.Class.IsSome = World.isAnimal character then
              $"{character.Name} is in the party as neither a hero nor an animal"
      // A fight in progress (docs/combat-rounds.md §4). A combatant who left is no longer in the order.
      match world.Combat with
      | None -> ()
      | Some combat ->
          for combatant in combat.Order do
              match world.Characters.TryFind combatant.Id with
              | None -> $"combatant {Id.character combatant.Id} is missing"
              | Some character when character.Location <> world.PartyLocation ->
                  $"{character.Name} fights from elsewhere"
              | _ -> ()

          // Evolve's CombatantJoined places a newcomer by this rule, so the order must keep it (#96).
          for ahead, behind in combat.Order |> List.pairwise do
              if ahead.Initiative < behind.Initiative then
                  $"the order of battle is not highest first ({Id.character ahead.Id} {ahead.Initiative} before {Id.character behind.Id} {behind.Initiative})"

          for shared, count in combat.Order |> List.countBy _.Id do
              if count > 1 then
                  $"{Id.character shared} is in the order of battle {count} times"

      for KeyValue(trader, shop) in world.Shops do
          if shop.Till < 0 || shop.Stock |> Map.exists (fun _ lots -> lots < 1) then
              $"{Id.character trader}'s shop has a till of {shop.Till} and a stock of {shop.Stock}"

      yield! Links.broken world ]

/// Broken invariants of one page that the worlds alone cannot show, given the world `before` it: fights begin one at a
/// time and with a foe, and on a round page nobody Down or Dead takes a turn: not anyone fallen at its start (a death save is not a turn;
/// a saving throw is not one either), nor anyone who fell to an earlier turn's hit.
let checkPage (before: World) (page: Page) : string list =
    let name id = before.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

    let began =
        page.Events
        |> List.fold
            (fun (world: World, broken) event ->
                let found =
                    match event with
                    | FightBegan _ when world.Combat.IsSome ->
                        [ $"page {page.Number}: a fight began while one was running" ]
                    | FightBegan combat when
                        not (combat.Order |> List.exists (fun combatant -> combatant.Side = FoeSide))
                        ->
                        [ $"page {page.Number}: a fight began with no foe" ]
                    | _ -> []

                Evolve.evolve world event, broken @ found)
            (before, [])
        |> snd

    let turnTaker =
        function
        | Checked(actor, (SkillCheck _ | AbilityCheck _), _, _, _)
        | Contested(actor, _, _, _, _)
        | Attacked(actor, _, _, _, _, _, _, _)
        | Closed(actor, _, _) -> Some actor
        | _ -> None

    // The rolls are in turn order, and so are the page's wounds: replaying up to each hit's own Damaged event (and the fall
    // it caused) shows who has fallen by each turn, so someone downed by an earlier turn this round is caught too (#96).
    // Someone healed on the page is not judged (#341).
    let healed =
        page.Events
        |> List.choose (function
            | Healed(who, _, _) -> Some who
            | _ -> None)

    let turns =
        if page.Round.IsNone then
            []
        else
            page.Rolls
            |> List.fold
                (fun (world: World, ahead: Event list, found) roll ->
                    let found =
                        match turnTaker roll |> Option.bind world.Characters.TryFind with
                        | Some actor when actor.Life <> Alive -> found @ [ actor.Id, actor.Life ]
                        | _ -> found

                    match roll with
                    | Attacked(_, target, _, _, _, true, _, _) ->
                        let wound =
                            ahead
                            |> List.tryFindIndex (function
                                | Damaged(who, _, _, _, _) -> who = target
                                | _ -> false)

                        match wound with
                        | Some index ->
                            let told, rest = ahead |> List.splitAt (index + 1)
                            let falls = rest |> List.takeWhile _.IsLifeChanged
                            Evolve.fold world (told @ falls), rest |> List.skip falls.Length, found
                        | None -> world, ahead, found
                    | _ -> world, ahead, found)
                (before, page.Events, [])
            |> fun (_, _, found) -> found
            |> List.distinctBy fst
            |> List.filter (fun (actor, _) -> not (List.contains actor healed))
            |> List.map (fun (actor, life) -> $"page {page.Number}: {name actor} takes a turn while {life}")

    began @ turns
