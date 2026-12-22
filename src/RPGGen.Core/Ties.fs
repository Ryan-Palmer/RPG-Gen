/// The arc writer's ties between its cast people (#266, docs/design/links-in-play.md), checked by code. Pure.
[<RequireQualifiedAccess>]
module RPGGen.Core.Ties

/// The most ties one draft keeps.
let most = 4

/// The kinds a tie can have: person to person only. Factions, homes and secrets come later.
let kinds =
    [ LinkKind.FriendlyTo
      LinkKind.HostileTo
      LinkKind.ParentOf
      LinkKind.SiblingOf
      LinkKind.SpouseOf
      LinkKind.RelativeOf
      LinkKind.Serves ]

/// The cast's people, whom a tie can join.
let people (arc: Arc) = arc.Cast |> List.filter _.Kind.IsCastPerson

/// A tie as a link between two people who stand for the cast entries, so that Links' own rules judge it.
let private asLink (tie: Tie) : Link =
    let node (CastKey key) = Node.Entity(Character(CharacterId key))

    Links.normal
        { From = node tie.From
          Kind = tie.Kind
          To = node tie.To }

/// The ties of a draft that can be, and a line for each one dropped: a name that is not one of the cast's people, a
/// person tied to themselves, a kind that is not offered, the same tie twice, two feelings of one person for another, or
/// two kinships of one pair. The first of two that clash is kept.
let ofDraft (arc: Arc) (draft: ArcDraft.Ties) : Tie list * string list =
    let cast = people arc

    let keyOf name = cast |> List.tryFind (fun entry -> StoryArc.sameName entry.Name name) |> Option.map _.Key

    draft.Ties
    |> List.fold
        (fun (kept: Tie list, dropped: string list) drafted ->
            let line = $"{drafted.From} {drafted.Kind} {drafted.To}"
            let drop why = kept, dropped @ [ $"{line}: {why}" ]

            match keyOf drafted.From, keyOf drafted.To with
            | Some from, Some toward ->
                let tie =
                    { From = from
                      Kind = drafted.Kind
                      To = toward
                      Open = drafted.Telling.IsOpen }

                let clashes held = asLink held = asLink tie || Links.rivals (asLink held) (asLink tie)

                if from = toward then drop "one person"
                elif not (List.contains drafted.Kind kinds) then drop "not a kind of tie"
                elif kept |> List.exists clashes then drop "clashes with an earlier tie"
                elif kept.Length >= most then drop "too many"
                else kept @ [ tie ], dropped
            | _ -> drop "not two of the cast's people")
        ([], [])
