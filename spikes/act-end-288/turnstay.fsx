/// #288, on paper: the turning point in reach after one smaller event while the party is at its place and has stayed
/// there for k pages. Over saved stories of 36 pages; the rule was made after the six of `play-28b` were read. It takes
/// every offered turning point as told, so it is the most the rule could do. No model.
/// dotnet fsi spikes/act-end-288/turnstay.fsx <run folder> ...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

type Found =
    { Page: int
      Waiting: int
      ToldLater: int
      CluesLater: int }

type Story =
    { Name: string
      Ended: int option
      AtPlaceOne: int
      AtPlaceNone: int
      AtPlaceOneFree: int
      Rule: (int * Found option) list }

let private read (folder: string) (story: StoryJudge.Story) =
    let pages = Array.ofList story.Pages

    let worlds =
        pages
        |> Array.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> Array.tail

    let last = pages.Length - 1
    let act = worlds[last].Arc.Value.Acts |> List.find (fun act -> act.Number = 1)
    let until = defaultArg act.Ended last

    let arcAt (page: int) = worlds[page].Arc.Value

    let turnAt (page: int) = StoryArc.turnOf 1 (arcAt page)

    let atTurnPlace (page: int) (world: World) =
        turnAt page
        |> Option.bind (StoryArc.placeOf (arcAt page))
        |> Option.exists (fun place -> place = world.PartyLocation)

    let told (page: int) = StoryArc.reachedNodes 1 (arcAt page)

    let early (page: int) =
        turnAt page |> Option.exists (fun turn -> turn.Reached.IsNone)
        && not (StoryArc.turnInReach worlds[page] 1 (arcAt page))

    let free (page: int) (beat: Beat) =
        let before = pages |> Array.truncate (page + 1) |> List.ofArray
        StoryArc.awaited worlds[page] before beat |> List.isEmpty

    let atPlace =
        [ 0 .. until - 1 ] |> List.filter (fun page -> early page && atTurnPlace page worlds[page])

    let one = atPlace |> List.filter (fun page -> told page >= 1)

    // A smaller event that waits at the same place takes a page first, and the page after it tells none.
    let smallerFirst (page: int) =
        let arc = arcAt page

        arc.Beats
        |> List.exists (fun beat ->
            beat.Act = 1
            && not beat.Turn
            && beat.Reached.IsNone
            && beat.Lost.IsNone
            && StoryArc.placeOf arc beat = Some worlds[page].PartyLocation
            && free page beat)

    let stays (from: int) (until: int) =
        [ from..until ]
        |> List.forall (fun page -> atTurnPlace (max 0 (min page (worlds.Length - 1))) worlds[page])

    let rule (k: int) =
        [ k..until ]
        |> List.tryPick (fun page ->
            let previous = page - 1
            let before = pages |> Array.truncate page |> List.ofArray

            if
                not (early previous && told previous >= 1 && stays (page - k) previous)
                || (turnAt previous |> Option.exists (free previous) |> not)
            then
                None
            else
                let at = if smallerFirst previous then page + 2 else page

                if
                    at > until
                    || not (stays page at)
                    || pages[at].Round.IsSome
                    || Arrival.busy before worlds[previous]
                    || (Evolve.pageEvents pages[previous] |> List.exists _.IsBeatGiven)
                then
                    None
                else
                    Some at)
        |> Option.filter (fun page ->
            match act.Ended with
            | Some ended -> page < ended
            | None -> true)
        |> Option.map (fun page ->
            let beats = (arcAt (page - 1)).Beats |> List.filter (fun beat -> beat.Act = 1 && not beat.Turn)

            let waiting = beats |> List.filter (fun beat -> beat.Reached.IsNone && beat.Lost.IsNone)

            let later =
                waiting
                |> List.filter (fun beat ->
                    (arcAt last).Beats
                    |> List.exists (fun now ->
                        now.Key = beat.Key && now.Reached |> Option.exists (fun reached -> reached >= page)))

            let clues =
                worlds[last].Notebook.Secrets
                |> List.filter (fun secret ->
                    secret.EarnedOn |> Option.exists (fun earned -> earned >= page)
                    && waiting |> List.exists (fun beat -> StoryArc.secretOf worlds[last].Notebook beat = Some secret))
                |> List.length

            { Page = page
              Waiting = waiting.Length
              ToldLater = later.Length
              CluesLater = clues })

    { Name = $"{Path.GetFileName folder}/{story.Scenario}-s{story.Seed}"
      Ended = act.Ended
      AtPlaceOne = one.Length
      AtPlaceNone = atPlace.Length - one.Length
      AtPlaceOneFree = one |> List.filter (fun page -> turnAt page |> Option.exists (free page)) |> List.length
      Rule = [ for k in 1..3 -> k, rule k ] }

let private stories =
    [ for folder in Array.skip 1 fsi.CommandLineArgs do
          match StoryJudge.readStories folder with
          | Ok found ->
              for story in found do
                  if story.Pages.Length >= 37 then
                      let world =
                          story.Pages
                          |> List.fold (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                      if world.Arc.IsSome then
                          yield read folder story
          | Error _ -> () ]

let private unended = stories |> List.filter _.Ended.IsNone
let private ended = stories |> List.filter _.Ended.IsSome
let private count (test: Story -> bool) (group: Story list) = group |> List.filter test |> List.length

printfn $"stories {stories.Length}: act 1 not ended {unended.Length}, ended {ended.Length}"

let oneStories = unended |> count (fun story -> story.AtPlaceOne > 0)
let noneStories = unended |> count (fun story -> story.AtPlaceNone > 0)
let onePages = unended |> List.sumBy _.AtPlaceOne
let nonePages = unended |> List.sumBy _.AtPlaceNone
let freePages = unended |> List.sumBy _.AtPlaceOneFree

printfn
    $"unended, at the turn's place before it is in reach: with 1+ smaller told {oneStories} stories, {onePages} pages ({freePages} with its people there); with none {noneStories} stories, {nonePages} pages"

let private early = ended |> count (fun story -> story.Ended.Value < 10)

for k in 1..3 do
    let found (story: Story) = story.Rule |> List.find (fun (stay, _) -> stay = k) |> snd

    let newly = unended |> List.choose found

    let sooner =
        ended
        |> List.choose (fun story -> found story |> Option.map (fun result -> story.Ended.Value, result))

    let before10 =
        stories
        |> count (fun story ->
            match found story, story.Ended with
            | Some result, _ -> result.Page < 10
            | None, Some page -> page < 10
            | None, None -> false)

    let pagesOf = newly |> List.map _.Page |> List.sort
    let gains = sooner |> List.map (fun (was, result) -> was - result.Page) |> List.sort
    let all = newly @ (sooner |> List.map snd)
    let lost = all |> List.sumBy _.Waiting
    let later = all |> List.sumBy _.ToldLater
    let clues = all |> List.sumBy _.CluesLater

    printfn
        $"stay {k}: unended that would end {newly.Length} on pages %A{pagesOf}; ended that end sooner {sooner.Length} by %A{gains}; acts ended before page 10: {before10} (now {early}); smaller events dropped {lost}, of which the story told {later} later, their clues found later {clues}"
