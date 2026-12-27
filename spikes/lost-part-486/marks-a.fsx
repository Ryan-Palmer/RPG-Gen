// Part A of docs/design/lost-part.md: by code, no model. Every number of the marks must be 0.
#load "cases.fsx"
open RPGGen.Core
open RPGGen.Engine
open Cases

let check name (cases: Case list) =
    let rows =
        [ for case in cases do
              let world = Evolve.ofPages case.Pages
              match LostPart.wanted case.Pages with
              | None -> case, [ "nothing asked" ], []
              | Some(beat, gone, entry) ->
                  let list = LostPart.carriers case.Pages beat
                  let owner = StoryArc.current world.Arc.Value |> Option.bind _.Front.Owner
                  let bad (carrier: LostPart.Carrier) =
                      (match carrier.Entity with
                       | Some(Character id) ->
                           let who = world.Characters[id]
                           who.Life = Dead || who.Attitude = Hostile || List.contains id world.Party || who.Tags.Contains "fled"
                       | Some(Item id) -> world.Items[id].Tags.Contains "destroyed" || (World.keeperOf world world.Items[id] |> Option.exists (fun who -> world.Characters[who].Life <> Dead))
                       | _ -> false)
                      || (carrier.Entry.IsSome && carrier.Entry = owner && carrier.Kind <> CastPlace)
                      || carrier.Entity = Some gone
                  let faults =
                      [ if List.exists bad list || list.Length > LostPart.most then "list"
                        for carrier in list do
                            let prompt = PartPrompts.writeUser world case.Pages beat entry carrier
                            // What the players know of the thing, the person and the place counts as shown.
                            let seen = PlayersView.seen case.Pages "" world
                            let known =
                                [ yield beat.What
                                  yield beat.Lead
                                  yield! case.Pages |> List.map _.Narration
                                  match carrier.Site with
                                  | LostPart.Stands place when not (seen.Unknown.Contains place) -> yield world.Locations[place].Description
                                  | _ -> ()
                                  match carrier.Entity with
                                  | Some(Item id) when PlayersView.showsItem seen id -> yield world.Items[id].Description
                                  | _ -> () ]
                            for told in LostPart.givesAway world (LostPart.hidden world beat) known prompt do
                                $"""leak {(if carrier.Look <> "" && not (LostPart.givesAway world [ told ] known carrier.Look).IsEmpty then "look" else "other")}"""
                            let draft: LostPart.Draft = { What = $"{carrier.Name} is there."; Lead = "There is something there." }
                            match LostPart.made world 99 beat carrier draft with
                            | None -> "not made"
                            | Some(made, cast) ->
                                let after = Evolve.fold world [ PartMoved(beat.Key, gone, 99, Some made, cast) ]
                                let fresh = StoryArc.problems after.Arc.Value |> List.except (StoryArc.problems world.Arc.Value)
                                if not fresh.IsEmpty then $"problem {fresh.Head}"
                                if { after with Arc = None } <> { world with Arc = None } then "the world changed" ]
                  case, faults, list ]
    let faults = rows |> List.collect (fun (case, faults, _) -> faults |> List.distinct |> List.map (fun fault -> case.Id, fault))
    let sizes = rows |> List.map (fun (_, _, list) -> list.Length)
    let having kind = rows |> List.filter (fun (_, _, list) -> list |> List.exists kind) |> List.length
    printfn "%s: %d cases, creatures %d; with nobody and nothing %d, one only %d; somebody met %d, a thing %d, the place %d, somebody not met %d" name cases.Length (cases |> List.filter _.Creature |> List.length) (sizes |> List.filter ((=) 0) |> List.length) (sizes |> List.filter ((=) 1) |> List.length) (having (fun one -> one.Entity.IsSome && StoryArc.canAct one.Kind)) (having (fun one -> one.Kind = CastThing)) (having (fun one -> one.Kind = CastPlace)) (having (fun one -> one.Entity.IsNone && StoryArc.canAct one.Kind))
    printfn "  faults %d: %A" faults.Length faults
check "saved" (saved ())
check "planted" (planted ())
