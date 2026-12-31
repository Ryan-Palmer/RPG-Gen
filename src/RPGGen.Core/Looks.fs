/// Whose look the storyteller's answer may not rewrite (docs/design/looks-and-roads.md).
module RPGGen.Core.Looks

/// The new looks that are dropped, each with its reason, and the other ops. A hero's: the player gave it, and what the answer
/// writes over it is a passing state; a lasting change is for the player to tell the DM. That of somebody who was dead before
/// the page: what it tells is the look of somebody else. `events`: the page's mechanics, whose own dead may still get
/// the look of a body.
let dropRewritten (world: World) (events: Event list) (ops: Op list) : Op list * Rejection list =
    let rewritten op =
        match op with
        | UpdateDescription(EntityRef.Character id, _) ->
            world.Characters.TryFind id
            |> Option.bind (fun who ->
                if who.Kind = PlayerCharacter then
                    Some $"how {who.Name} looks is the player's to say; a passing state is no look"
                elif who.Life = Dead && not (List.contains (LifeChanged(id, Dead)) events) then
                    Some $"{who.Name} was dead before this page, and keeps their look"
                else
                    None)
            |> Option.map (fun why -> { Op = op; Errors = [ why ] })
        | _ -> None

    ops |> List.filter (rewritten >> Option.isNone), ops |> List.choose rewritten
