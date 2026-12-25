/// Clues that heal themselves (#486, docs/design/clue-healing.md): a waiting clue of the notebook whose holder could give it
/// once and now cannot moves to somebody or something else, in new words. Code says when, and who may carry it; the model
/// picks one of them and writes the words. The player never sees it move.
module RPGGen.Core.Healing

/// What the model writes.
module HealDraft =
    /// Holder: the id of one of the carriers (`Healing.siteId`).
    type Clue = { Holder: string; Clue: string }

/// At most so many carriers in one request.
let private maxCarriers = 8

/// On how many turn pages from the loss it is tried.
let private tries = 3

/// Somebody or something that may hold the clue from now on.
type Carrier =
    {
        Site: ClueSite
        /// For the request: who or what it is to the lost holder or to the party.
        Why: string
    }

/// A clue to be moved.
type Loss =
    {
        Place: Notebook.ClueRef
        Secret: Secret
        Clue: Clue
        /// What became of its holder, in words.
        How: string
        /// What is left of the holder for the new clue, in one sentence.
        Left: string
        Carriers: Carrier list
    }

/// What became of a holder who can no longer give a clue. A place is never lost, nor is somebody the party left behind.
let private fate (world: World) (site: ClueSite) : string option =
    match site with
    | WithPerson id ->
        match World.tryCharacter id world with
        | None -> Some "is no longer in the story"
        | Some who when who.Life = Dead -> Some "is dead"
        | Some who when who.Tags.Contains "fled" -> Some "has fled and will not come back"
        | Some who when who.Attitude = Hostile -> Some "has turned against the party"
        | Some _ -> None
    | OnThing id ->
        match World.tryItem id world with
        | None -> Some "is gone"
        | Some item when item.Tags.Contains "destroyed" -> Some "is lost or destroyed"
        | Some _ -> None
    | AtPlace _
    | Anywhere _ -> None

let private lost world site = (fate world site).IsSome

/// Who carries a thing, or where it lies, however deep in containers.
let private bearer (world: World) (id: ItemId) =
    World.tryItem id world |> Option.bind (fun item -> Notebook.outermost world Set.empty item.Holder)

/// The party's own thing. Its clue is left as it is: it is not about the thing, and turns up anywhere (`Notebook.reachable`).
let private ofParty (world: World) (site: ClueSite) =
    match site with
    | OnThing id ->
        match bearer world id with
        | Some(HeldBy who) -> List.contains who world.Party
        | _ -> false
    | _ -> false

let private left (world: World) (site: ClueSite) =
    match site with
    | WithPerson id when World.tryCharacter id world |> Option.exists (fun who -> who.Life = Dead) ->
        "The dead say nothing more, but the body and what they carried can still show something."
    | WithPerson _ -> "They tell the party nothing now."
    | OnThing _
    | AtPlace _
    | Anywhere _ -> "Nobody can find or read it again."

/// A holder that this world has, and that could give the clue.
let private could (world: World) (site: ClueSite) =
    match site with
    | WithPerson id -> (World.tryCharacter id world).IsSome && not (lost world site)
    | OnThing id -> (World.tryItem id world).IsSome && not (lost world site)
    | AtPlace _
    | Anywhere _ -> false

/// The name of a holder, for the request.
let siteName (world: World) (site: ClueSite) =
    match site with
    | WithPerson id -> World.tryCharacter id world |> Option.map _.Name |> Option.defaultValue "somebody"
    | OnThing id -> World.tryItem id world |> Option.map _.Name |> Option.defaultValue "a thing"
    | AtPlace id -> World.placeName world id
    | Anywhere _ -> "anywhere"

/// A holder's id in the request and the answer.
let siteId (site: ClueSite) =
    match site with
    | WithPerson id -> $"person:{Id.character id}"
    | OnThing id -> $"thing:{Id.item id}"
    | AtPlace id -> $"place:{Id.location id}"
    | Anywhere _ -> "anywhere"

/// The clue was already the story's in this world: in the notebook, or in the act's plan.
let private known (truth: string) (text: string) (world: World) =
    world.Notebook.Secrets
    |> List.exists (fun secret -> secret.Truth = truth && secret.Clues |> List.exists (fun clue -> clue.Text = text))
    || world.Arc
       |> Option.exists (fun arc ->
           arc.Beats
           |> List.exists (fun beat ->
               beat.Lead = truth && beat.Routes |> List.exists (fun route -> route.Text = text)))

/// The act's plan is done with this secret: its beat has happened or is lost.
let private over (world: World) (truth: string) =
    world.Arc
    |> Option.exists (fun arc ->
        arc.Beats |> List.exists (fun beat -> beat.Lead = truth && not (StoryArc.waiting beat)))

/// Who may hold the clue now. `worlds`: after each page. `had`: the last of them in which its holder could give it.
let private carriers (pages: Page list) (worlds: World list) (world: World) (secret: Secret) (clue: Clue) (had: World) =
    let seen = PlayersView.seen pages "" world

    // The step after this page wrote the secret: what the party did on later pages counts.
    let written =
        worlds
        |> List.tryFindIndex (fun past -> past.Notebook.Secrets |> List.exists (fun held -> held.Truth = secret.Truth))
        |> Option.defaultValue (pages.Length - 1)

    let since = List.zip pages worlds |> List.skip (written + 1)

    let dealtWith (person: Character) =
        since
        |> List.exists (fun (page, then') ->
            World.tryCharacter person.Id then'
            |> Option.exists (fun there -> there.Location = then'.PartyLocation)
            && [ page.Input; page.Beat; page.Narration ] |> List.exists (PlayersView.named person.Name))

    let beenSince =
        worlds[written].PartyLocation :: (since |> List.map (fun (_, then') -> then'.PartyLocation))
        |> Set.ofList

    // Whoever is behind the act does not give it away.
    let behind =
        world.Arc
        |> Option.bind (fun arc ->
            StoryArc.current arc
            |> Option.bind _.Front.Owner
            |> Option.bind (fun key -> StoryArc.tryCast key arc)
            |> Option.bind StoryArc.entityOf)

    // What is left of the holder: the party is nearly always there when it is lost, so no rule about that applies.
    let remains =
        match clue.Site with
        | WithPerson id ->
            match World.tryCharacter id world with
            | Some who when who.Life = Dead ->
                [ for item in world.Items.Values do
                      if item.Holder = HeldBy id && not (item.Tags.Contains "destroyed") then
                          { Site = OnThing item.Id
                            Why = $"{who.Name} had it when they died" }
                  if world.Locations.ContainsKey who.Location then
                      { Site = AtPlace who.Location
                        Why = $"{who.Name} died here" } ]
            | _ -> []
        | OnThing id ->
            match bearer had id with
            | Some(InLocation place) -> Some place
            | Some(HeldBy who) -> World.tryCharacter who had |> Option.map _.Location
            | Some(InContainer _)
            | None -> None
            |> Option.map (fun place ->
                { Site = AtPlace place
                  Why = $"{siteName world clue.Site} was here last" })
            |> Option.toList
        | AtPlace _
        | Anywhere _ -> []

    let people =
        world.Characters.Values
        |> Seq.filter (fun person ->
            person.Kind = NonPlayer
            && not (List.contains person.Id world.Party)
            && could world (WithPerson person.Id)
            && Some(Character person.Id) <> behind
            && PlayersView.showsCharacter seen person.Id
            && not (dealtWith person))
        |> Seq.sortBy (fun person -> if person.Location = world.PartyLocation then 0 else 1)
        |> Seq.map (fun person ->
            { Site = WithPerson person.Id
              Why = $"the party knows them; they are at {World.placeName world person.Location}" })
        |> List.ofSeq

    let places =
        world.Locations.Values
        |> Seq.filter (fun place -> not (seen.Unknown.Contains place.Id) && not (beenSince.Contains place.Id))
        |> Seq.map (fun place ->
            { Site = AtPlace place.Id
              Why = "a place the party knows of and has not searched" })
        |> List.ofSeq

    let others =
        secret.Clues
        |> List.filter (fun other -> other.Text <> clue.Text && other.FoundOn.IsNone)
        |> List.map _.Site

    remains @ people @ places
    |> List.filter (fun carrier -> not (List.contains carrier.Site others))
    |> List.distinctBy _.Site
    |> List.truncate maxCarriers

/// The first clue to be moved after the last of `pages`, if any. `world`: after them, with the notebook as code moved it.
/// None in a fight, for `tries` pages after the loss, and while nobody may carry it.
let wanted (pages: Page list) (world: World) : Loss option =
    if world.Combat.IsSome || pages.IsEmpty then
        None
    else
        let waits =
            [ for secretIndex, secret in List.indexed world.Notebook.Secrets do
                  if
                      not (Notebook.earned secret)
                      && not ((World.parked world).Contains secret.Truth)
                      && not (over world secret.Truth)
                  then
                      for clueIndex, clue in List.indexed secret.Clues do
                          match clue.FoundOn, fate world clue.Site with
                          | None, Some how ->
                              ({ Secret = secretIndex
                                 Clue = clueIndex }
                              : Notebook.ClueRef),
                              secret,
                              clue,
                              how
                          | _ -> () ]

        if waits.IsEmpty then
            None
        else
            let worlds = Pacing.worldsOf pages

            // A fight may go on for longer, and nothing is asked in it.
            let turnsSince page = pages |> List.skip (page + 1) |> List.filter _.Round.IsNone |> List.length

            waits
            |> List.tryPick (fun (place, secret, clue, how) ->
                // The last page on which the holder could still give it, as this same clue.
                let good =
                    worlds
                    |> List.tryFindIndexBack (fun past -> known secret.Truth clue.Text past && could past clue.Site)

                match good with
                | Some page when
                    page + 1 < worlds.Length && turnsSince page <= tries && not (ofParty worlds[page] clue.Site)
                    ->
                    match carriers pages worlds world secret clue worlds[page] with
                    | [] -> None
                    | choices ->
                        Some
                            { Place = place
                              Secret = secret
                              Clue = clue
                              How = how
                              Left = left world clue.Site
                              Carriers = choices }
                | _ -> None)

/// The notebook with the clue moved, in its own place. Each problem is a line for the retry.
let moved (loss: Loss) (notebook: DmNotebook) (draft: HealDraft.Clue) : Result<DmNotebook, string list> =
    let text = Notebook.tidy draft.Clue

    let site = loss.Carriers |> List.map _.Site |> List.tryFind (fun site -> siteId site = draft.Holder)

    let same (one: string) (other: string) = System.String.Equals(one, other, System.StringComparison.OrdinalIgnoreCase)

    match site with
    | None -> Error [ $"{draft.Holder} is not one of those who can hold it" ]
    | Some _ when text = "" -> Error [ "the clue has no words" ]
    // Before `tidy` cuts it: half a sentence is no clue.
    | Some _ when draft.Clue.Trim().Length > Notebook.maxLine ->
        Error [ $"the clue is longer than {Notebook.maxLine} characters" ]
    | Some _ when loss.Secret.Clues |> List.exists (fun clue -> same clue.Text text) ->
        Error [ "the clue has the words of an old one; write it anew for its new holder" ]
    | Some site ->
        let clue =
            { loss.Clue with
                Text = text
                Site = site
                Was = Some(loss.Clue.Was |> Option.defaultValue loss.Clue.Text) }

        Ok
            { notebook with
                Secrets =
                    notebook.Secrets
                    |> List.mapi (fun secretIndex secret ->
                        if secretIndex = loss.Place.Secret then
                            { secret with
                                Clues =
                                    secret.Clues
                                    |> List.mapi (fun clueIndex held ->
                                        if clueIndex = loss.Place.Clue then clue else held) }
                        else
                            secret) }
