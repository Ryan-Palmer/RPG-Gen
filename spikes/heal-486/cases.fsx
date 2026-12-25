// #486: a loss forced on the opening of each saved story. Shared by ask.fsx (test B) and words.fsx (no model).
open System
open RPGGen.Core
open RPGGen.Eval

let openingsOf (oneAWorld: bool) (files: string[]) =
    files
    |> Array.collect (fun file ->
        match Images.readSet file with
        | Ok stories -> [| for _, _, story in stories -> List.head (List.ofSeq story) |]
        | Error error ->
            printfn "skipped: %s" error
            [||])
    |> Array.filter (fun page -> page.Number = 0 && page.Plotted.IsSome)
    |> Array.distinctBy (fun page ->
        if oneAWorld then
            (Evolve.ofPages [ page ]).Bible.Title
        else
            page.Narration)
    // The act's plan has its own clues, which play feeds in one beat at a time: here all that have a holder already.
    |> Array.map (fun page ->
        let world = Evolve.ofPages [ page ]

        let planned =
            world.Arc
            |> Option.map (fun arc ->
                [ for beat in arc.Beats do
                      { Truth = beat.Lead
                        EarnedOn = None
                        Clues =
                          [ for route in beat.Routes do
                                match route.Via |> Option.bind (fun key -> StoryArc.tryCast key arc) |> Option.bind (StoryArc.siteOf world) with
                                | Some site ->
                                    { Text = route.Text
                                      Site = site
                                      FoundOn = None
                                      Was = None }
                                | None -> () ] } ])
            |> Option.defaultValue []
            |> List.filter (fun secret -> not secret.Clues.IsEmpty)

        let held = world.Notebook.Secrets |> List.map _.Truth

        { page with
            Plotted =
                Some
                    { world.Notebook with
                        Secrets = world.Notebook.Secrets @ (planned |> List.filter (fun secret -> not (List.contains secret.Truth held))) } })

/// The page after the opening, on which the holder is lost, told in plain words.
let forced (world: World) (site: ClueSite) (kind: string) =
    let name = Healing.siteName world site

    let events, told =
        match site, kind with
        | WithPerson id, "dead" ->
            [ LifeChanged(id, Dead) ], $"{name} clutches at the air, falls, and does not breathe again. {name} is dead."
        | WithPerson id, "hostile" ->
            [ AttitudeChanged(id, Hostile) ], $"{name}'s face hardens. \"You are no friends of mine,\" comes the answer. {name} is the party's enemy now."
        | WithPerson id, "fled" ->
            [ TagSet(Character id, "fled") ], $"{name} turns and runs, and is gone. {name} will not come back."
        | OnThing id, "destroyed" -> [ ItemDestroyed(id, "forced") ], $"{name} breaks apart and is lost for good."
        | _ -> [], ""

    events, told

let kinds = [ "dead"; "hostile"; "destroyed"; "fled" ]

/// The page tells of the loss as the party sees it, so the holder is where the party is.
let present (world: World) (site: ClueSite) =
    match site with
    | WithPerson id -> World.tryCharacter id world |> Option.exists (fun who -> who.Location = world.PartyLocation)
    | OnThing id ->
        World.tryItem id world |> Option.bind (fun item -> Notebook.outermost world Set.empty item.Holder) = Some(InLocation world.PartyLocation)
    | _ -> false

/// Kinds in turn, so that each is seen; the next kind that this opening can give when it has no such holder.
let casesOf (openings: Page[]) =
    openings
    |> Array.indexed
    |> Array.choose (fun (index, opening) ->
        let world = Evolve.ofPages [ opening ]

        List.init kinds.Length (fun step -> kinds[(index + step) % kinds.Length])
        |> List.tryPick (fun kind ->
            [ for secret in world.Notebook.Secrets do
                  for clue in secret.Clues do
                      clue.Site ]
            |> List.filter (present world)
            |> List.tryPick (fun site ->
                match forced world site kind with
                | [], _ -> None
                | events, told ->
                    let page =
                        { opening with
                            Number = 1
                            Input = "We wait."
                            Beat = told
                            Summary = told
                            Narration = told
                            ChapterTitle = None
                            Events = events
                            Arced = None
                            Plotted = None }

                    let pages = [ opening; page ]
                    let world = Evolve.ofPages pages
                    Healing.wanted pages world |> Option.map (fun loss -> kind, pages, world, loss))))

