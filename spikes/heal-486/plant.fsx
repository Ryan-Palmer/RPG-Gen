// #486 test A, offline: `Healing.wanted` on every saved story as it was played, and with a loss planted: on up to three pages of each
// story, each person or thing that holds a waiting clue is killed, turned, sent away or destroyed. Counts only.
// Usage: bash spikes/heal-486/run.sh .run/heal-build plant.fsx
#load "count.fsx"
open RPGGen.Core
open Count

let quiet (story: Page list) (world: World) = world.Combat.IsNone && not (Aftermath.outsidePlot story)

// As played: how often it would ask, and never where count.fsx's own look at the holder says that nothing is lost.
let played =
    stories
    |> Array.Parallel.map (fun story ->
        [ for index in 1 .. story.Length - 1 do
              let pages = List.truncate (index + 1) story
              let world = Evolve.ofPages pages
              if quiet pages world then
                  match Healing.wanted pages world with
                  | Some loss -> yield (lost world loss.Clue.Site).IsSome
                  | None -> () ])

let asked = played |> Array.filter (List.isEmpty >> not)
printfn "\nAS PLAYED: asked in %d of %d stories, on %d pages; on a holder who is not lost: %d" asked.Length stories.Length (asked |> Array.sumBy _.Length) (asked |> Seq.concat |> Seq.filter not |> Seq.length)

let plants (site: ClueSite) =
    match site with
    | WithPerson id -> [ "dead", LifeChanged(id, Dead); "hostile", AttitudeChanged(id, Hostile); "fled", TagSet(Character id, "fled") ]
    | OnThing id -> [ "destroyed", ItemDestroyed(id, "planted") ]
    | _ -> []

/// Pages after the secret was written, with the world after each.
let later (pages: Page list) (loss: Healing.Loss) =
    List.zip pages (Pacing.worldsOf pages)
    |> List.skipWhile (fun (_, world) -> world.Notebook.Secrets |> List.forall (fun secret -> secret.Truth <> loss.Secret.Truth))
    |> List.tail

let words (text: string) = System.Text.RegularExpressions.Regex.Split(text, "[^A-Za-z0-9'-]+") |> Set.ofArray

/// The rule for people and places, looked up from the pages by itself: a place the party was at since, that is not what is left
/// of the holder; a person who was there on a page whose words hold the whole name.
let ruled (pages: Page list) (world: World) (loss: Healing.Loss) =
    let later = later pages loss
    loss.Carriers
    |> List.exists (fun carrier ->
        match carrier.Site with
        | AtPlace place -> carrier.Why.StartsWith "a place the party knows" && later |> List.exists (fun (_, world) -> world.PartyLocation = place)
        | WithPerson id ->
            let name = words world.Characters[id].Name
            later |> List.exists (fun (page, then') ->
                (World.tryCharacter id then' |> Option.exists (fun who -> who.Location = then'.PartyLocation))
                && name.IsSubsetOf(words (page.Input + " " + page.Beat)))
        | _ -> false)

/// People offered who were there on a later page and named only in its narration: the party may have dealt with them there.
let onlyTold (pages: Page list) (world: World) (loss: Healing.Loss) =
    loss.Carriers
    |> List.exists (fun carrier ->
        match carrier.Site with
        | WithPerson id ->
            later pages loss |> List.exists (fun (page, then') ->
                (World.tryCharacter id then' |> Option.exists (fun who -> who.Location = then'.PartyLocation))
                && PlayersView.named world.Characters[id].Name page.Narration)
        | _ -> false)

let told = System.Collections.Concurrent.ConcurrentQueue<int>()

let spread (items: 'item list) =
    if items.Length <= 3 then items else [ items.Head; items[items.Length / 2]; List.last items ]

let planted =
    stories
    |> Array.Parallel.collect (fun story ->
        let worlds = Pacing.worldsOf story
        [| for index in spread [ for index in 1 .. story.Length - 1 do
                                     let pages = List.truncate (index + 1) story
                                     if quiet pages worlds[index] && story[index].Round.IsNone
                                        && waiting worlds[index - 1] |> List.exists (fun (key, site) -> not (plants site).IsEmpty && (lost worlds[index] site).IsNone && waiting worlds[index] |> List.contains (key, site)) then index ] do
               let before = waiting worlds[index - 1]
               for key, site in waiting worlds[index] |> List.filter (fun held -> List.contains held before && (lost worlds[index] (snd held)).IsNone) |> List.distinctBy snd do
                   for how, event in plants site do
                       let pages = List.truncate index story @ [ { story[index] with Events = story[index].Events @ [ event ] } ]
                       let world = Evolve.ofPages pages
                       let party = world.Party |> List.map WithPerson
                       match Healing.wanted pages world with
                       | None -> how, story.Head.Narration, "nobody can carry it, or not asked", [], false
                       | Some loss ->
                           let sites = loss.Carriers |> List.map _.Site
                           // Each looked up again here, not with Healing's own words for it.
                           let bad =
                               loss.Clue.Site <> site
                               || sites |> List.exists (fun site -> (lost world site).IsSome || List.contains site party)
                               || sites.Length > 8
                               || (List.distinct sites).Length <> sites.Length
                               || ruled pages world loss
                           if onlyTold pages world loss then told.Enqueue 1
                           how, story.Head.Narration, "asked", sites, bad |])

for how, group in planted |> Array.groupBy (fun (how, _, _, _, _) -> how) do
    let asked = group |> Array.filter (fun (_, _, said, _, _) -> said = "asked")
    let have pick = asked |> Array.filter (fun (_, _, _, sites, _) -> List.exists pick sites) |> Array.length
    printfn "%-10s planted %5d in %d stories; asked %5d; with a person to pick %d, a place %d, a thing %d; one choice only %d; against the rule %d"
        how group.Length (group |> Array.distinctBy (fun (_, story, _, _, _) -> story) |> Array.length) asked.Length (have _.IsWithPerson) (have _.IsAtPlace) (have _.IsOnThing)
        (asked |> Array.filter (fun (_, _, _, sites, _) -> sites.Length = 1) |> Array.length) (asked |> Array.filter (fun (_, _, _, _, bad) -> bad) |> Array.length)
printfn "asked with a person who was there and named in a later narration only: %d" told.Count
