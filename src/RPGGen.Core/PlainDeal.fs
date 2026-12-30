/// What already stands between the party and somebody here (#605, docs/design/plain-deal.md): a thing for sale at its price, a promise
/// for a deed that is done, a beaten foe who does not resist. A lost roll costs what the party wanted beyond that, never the thing
/// itself. The roll stays. Not for a fight.
module RPGGen.Core.PlainDeal

/// What stands, as the question tells it: names and gold.
type Standing =
    /// The things of this person's shop that the player's words name, each with its price.
    | ForSale of seller: string * wares: (string * int) list
    /// This person's promises for what the party has done, or has with them: the gold (0 for a thing), and what for.
    | Due of from: string * promises: (int * string) list
    /// Beaten foes who are here, dead or hurt and yielded, with what each openly holds; nobody who holds nothing.
    | Yielded of foes: (CharacterId * string * string list) list

/// The party has done what this promise is for, as far as the log knows: the quest that names the promiser has ended well, or the party
/// holds what an open one asks for.
let private isDone (world: World) (from: Character) =
    world.Quests.Values
    |> Seq.exists (fun quest ->
        QuestPaid.names quest from
        && (quest.Status.IsCompleted
            || quest.Status = Active
               && not (List.append (QuestPaid.goods world quest) (QuestPaid.proofs world quest)).IsEmpty))

let private wares (world: World) (input: string) (seller: CharacterId) =
    match Trade.shopOf world seller with
    | Error _ -> []
    | Ok(_, shop) ->
        [ for name, good in Trade.stock shop do
              if good.Lots > 0 && Cues.namesThing input good.Item then
                  name, good.Asked
          for good in Trade.shelf world seller shop do
              if good.Barred.IsNone && Cues.namesThing input good.Item then
                  good.Item.Name, good.Asked ]

/// Whom the roll is against. When it names nobody, the one person here whom the player's words name.
let private other (world: World) (input: string) (against: CharacterId option) =
    match against with
    | Some who -> world.Characters.TryFind who
    | None ->
        Asked.company world
        |> List.filter (fun person -> Cues.namesSomeone person.Name (Id.character person.Id) input)
        |> function
            | [ person ] -> Some person
            | _ -> None

/// A foe whom the party beat, here, who cannot or does not resist. Not a body that the story only told of: that may hide a clue.
let private isDown (world: World) (foe: Character) =
    Asked.isBeaten world foe.Id
    || foe.Life = Dead
       && world.PaidFoes.Contains foe.Id
       && foe.Location = world.PartyLocation
       && not (List.contains foe.Id world.Party)

/// What stands where a hero's roll would settle it, or None. Persuasion is the roll that a purchase or a claim gets. Investigation and
/// Sleight of Hand are those of a search of the beaten; a look about counts only when it is against one of them. A lie or a threat may
/// cost what stood.
let standing (world: World) (input: string) (action: PlannedAction) : Standing option =
    let rolled =
        match action.Kind with
        | Check(_, kind, _, _, against) -> Some(kind, against |> Option.map (Id.obstacle >> CharacterId))
        | Contest(kind, opponent, _) -> Some(kind, Some opponent)
        | _ -> None

    let down against =
        world.Characters.Values
        |> Seq.filter (fun foe -> isDown world foe && against |> Option.forall ((=) foe.Id))
        |> Seq.map (fun foe -> foe.Id, foe.Name, Asked.holdings world foe.Id |> List.map _.Name)
        |> Seq.filter (fun (_, _, things) -> not things.IsEmpty)
        |> Seq.toList
        |> function
            | [] -> None
            | foes -> Some(Yielded foes)

    match rolled with
    | _ when world.Combat.IsSome || not (List.contains action.Actor world.Party) -> None
    | Some((SkillCheck Persuasion | AbilityCheck Charisma), against) ->
        other world input against
        |> Option.bind (fun person ->
            let promises = Promises.opened world |> List.filter (fun promise -> promise.From = person.Id)

            match wares world input person.Id with
            | _ when not promises.IsEmpty && isDone world person ->
                Some(Due(person.Name, promises |> List.map (fun promise -> promise.Amount, promise.For)))
            | [] -> None
            | wares -> Some(ForSale(person.Name, wares)))
    | Some((SkillCheck(Investigation | SleightOfHand) | AbilityCheck(Intelligence | Dexterity)), against) ->
        down against
    | Some((SkillCheck Perception | AbilityCheck Wisdom), (Some _ as against)) -> down against
    | _ -> None

/// What stands though the party lost a roll there, each once.
let kept (before: World) (input: string) (played: (PlannedAction * RollResult list) list) : Standing list =
    played
    |> List.filter (fun (action, rolls) ->
        rolls
        |> List.exists (function
            | Checked(who, _, _, _, false)
            | Contested(who, _, _, _, false) -> who = action.Actor
            | _ -> false))
    |> List.choose (fst >> standing before input)
    |> List.distinct

/// The beaten among them: a lost roll does not close their hands (`Denials.FailedAgainst`).
let yielded (kept: Standing list) =
    kept
    |> List.collect (function
        | Yielded foes -> foes |> List.map (fun (id, _, _) -> id)
        | ForSale _
        | Due _ -> [])
    |> Set.ofList
