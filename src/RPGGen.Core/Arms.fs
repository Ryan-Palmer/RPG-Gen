/// Which weapons the storyteller is told of (#429). Everybody made with no other stat block gets the commoner's, whose club
/// is there for a fight's numbers: told of it, the page put a club in the hand of every baker and ferryman.
module RPGGen.Core.Arms

open FsToolkit.ErrorHandling

/// The club as the stat block handed it out, where it was put: in their hand, with nothing said of it. One that an op
/// made has words of its own or was put away, and so has one that changed hands (a transfer unequips it).
let private issued (holder: Character) (item: Item) =
    match item.Kind with
    | Weapon key ->
        holder.StatBlock = Some Srd.commoner.Key
        && List.contains key Srd.commoner.Gear
        && item.Name = (Srd.tryWeapon key |> Option.map _.Name |> Option.defaultValue "")
        && item.Description = ""
        && holder.Equipped.Contains item.Id
    | _ -> false

/// Is the storyteller told that this is here? Everything is, but the club a harmless commoner was issued with. It is told
/// once they are hostile or in a fight, when their own look names it, and when they are down or dead: their body can be
/// searched. They have it all the time (`World.itemsHeldBy`).
let told (world: World) (id: ItemId) =
    option {
        let! item = world.Items.TryFind id

        let! holder =
            match item.Holder with
            | HeldBy who -> world.Characters.TryFind who
            | _ -> None

        let fights =
            world.Combat
            |> Option.exists (fun fight -> fight.Order |> List.exists (fun combatant -> combatant.Id = holder.Id))

        return
            not (issued holder item)
            || List.contains holder.Id world.Party
            || holder.Attitude = Hostile
            || holder.Life <> Alive
            || fights
            || Cues.namesThing $"{holder.Visual} {holder.Description}" item
    }
    |> Option.defaultValue true
