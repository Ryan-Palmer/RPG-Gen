/// Questions about the web of links (#226, docs/design/story-arc.md section 14): who knows what, what is near what,
/// and how two things are connected. Pure; the graph is made from the world when asked, never stored. Every answer
/// comes in a fixed order (the order the links were made), so a prompt built from one is the same on every run.
module RPGGen.Core.Graph

// ---------- Which links ----------

/// The links that hold: the DM's view.
let truth (world: World) : Link list = world.Links |> List.filter _.Holds |> List.map _.Link

/// The links someone takes as true, false ones among them. Nothing here says which are false, so the party's view can
/// be shown to the players.
let believedBy (who: Knower) (world: World) : Link list =
    world.Links |> List.filter _.KnownBy.Contains(who) |> List.map _.Link

/// The links `holder` thinks `other` takes as true.
let supposedOf (holder: Knower) (other: Knower) (world: World) : Link list =
    world.Links
    |> List.filter _.Supposed.Contains({ Holder = holder; Other = other })
    |> List.map _.Link

/// The links `holder` takes as true and thinks `other` does not know: what they can hide, or reveal.
let secretFrom (holder: Knower) (other: Knower) (world: World) : Link list =
    let supposed = supposedOf holder other world |> Set.ofList
    believedBy holder world |> List.filter (supposed.Contains >> not)

/// The links someone wrongly takes as true: lies they were told and old news. For the DM only.
let mistakesOf (who: Knower) (world: World) : Link list =
    world.Links
    |> List.filter (fun record -> not record.Holds && record.KnownBy.Contains who)
    |> List.map _.Link

// ---------- Walking them ----------
// Over any of the lists above. A link is followed both ways.

/// The links that start or end at a node: "what does X know about Y" is `touching y (believedBy x world)`.
let touching (node: Node) (links: Link list) = links |> List.filter (fun link -> link.From = node || link.To = node)

/// Every node reached, nearest first, with the links walked to it (last first). One more link on each round.
[<TailCall>]
let rec private spread
    (links: Link list)
    (steps: int)
    (reached: (Node * Link list) list)
    (edge: (Node * Link list) list)
    =
    let seen = reached |> List.map fst |> Set.ofList

    let next =
        if steps <= 0 then
            []
        else
            edge
            |> List.collect (fun (node, walked) ->
                touching node links
                |> List.map (fun link -> (if link.From = node then link.To else link.From), link :: walked))
            |> List.distinctBy fst
            |> List.filter (fst >> seen.Contains >> not)

    if next.IsEmpty then reached else spread links (steps - 1) (reached @ next) next

/// The nodes at most `steps` links from `start`, nearest first, with how far each is. `start` itself is first, at 0.
let within (steps: int) (start: Node) (links: Link list) : (Node * int) list =
    spread links steps [ start, [] ] [ start, [] ]
    |> List.map (fun (node, walked) -> node, walked.Length)

/// The links of a shortest way from one node to another, in order; the first made of equals. None when nothing joins
/// them, empty from a node to itself.
let path (start: Node) (goal: Node) (links: Link list) : Link list option =
    spread links links.Length [ start, [] ] [ start, [] ]
    |> List.tryFind (fun (node, _) -> node = goal)
    |> Option.map (snd >> List.rev)
