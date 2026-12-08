/// Things that must always be true of a world, checked by the property tests and by every eval run.
module RPGGen.Core.Invariants

[<TailCall>]
let rec private noLoop (w: World) (id: ItemId) (seen: Set<ItemId>) =
    if seen.Contains id then
        false
    else
        match w.Items.TryFind id with
        | Some { Holder = InContainer parent } -> noLoop w parent (seen.Add id)
        | _ -> true

/// Broken invariants of `w`, given the world `before` it (for "nothing removed" and "the dead stay dead").
let check (before: World) (w: World) : string list =
    [ for id in w.Party do
          match w.Characters.TryFind id with
          | Some c when c.Location <> w.PartyLocation -> $"{c.Name} is not with the party"
          | None -> $"party member {Id.character id} is missing"
          | _ -> ()
      for c in w.Characters.Values do
          if not (c.Hp.Current >= 0 && c.Hp.Current <= c.Hp.Max && c.Hp.Temp >= 0) then $"{c.Name} HP {c.Hp}"
          if c.Exhaustion < 0 || c.Exhaustion > 6 then $"{c.Name} exhaustion {c.Exhaustion}"
          if c.Gold < 0 then $"{c.Name} gold {c.Gold}"
          if not (w.Locations.ContainsKey c.Location) then $"{c.Name} is nowhere"
          if (c.Life = Down) <> (c.Hp.Current = 0 && c.Life <> Dead) then $"{c.Name} down/HP mismatch {c.Life} {c.Hp}"
          for i in c.Equipped do
              match w.Items.TryFind i with
              | Some item when item.Holder = HeldBy c.Id -> ()
              | _ -> $"{c.Name} equips {Id.item i} without holding it"
      for i in w.Items.Values do
          let holderExists =
              match i.Holder with
              | InLocation l -> w.Locations.ContainsKey l
              | HeldBy c -> w.Characters.ContainsKey c
              | InContainer b -> w.Items.ContainsKey b

          if not holderExists then $"{i.Name} has a missing holder"
          if not (noLoop w i.Id Set.empty) then $"{i.Name} is in a container loop"
      for KeyValue(id, c) in before.Characters do
          match w.Characters.TryFind id with
          | None -> $"{c.Name} was removed"
          | Some now when c.Life = Dead && now.Life <> Dead -> $"{c.Name} came back from the dead"
          | _ -> ()
      for id in
          Seq.concat
              [ w.Characters.Keys |> Seq.map Id.character
                w.Items.Keys |> Seq.map Id.item
                w.Locations.Keys |> Seq.map Id.location ] do
          if not (Slug.isValid id) then $"bad id {id}"
      if not (List.isEmpty before.Party) && w.Party <> before.Party then "the party changed" ]
