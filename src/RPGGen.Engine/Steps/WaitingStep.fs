/// A danger that neither comes nor goes (#383, docs/design/waiting-dangers.md section 7): the question before the Resolver,
/// and the notes that go with its answer. Core (WaitingDangers.fs) decides when it is asked and what an ending does.
module RPGGen.Engine.WaitingStep

open System
open RPGGen.Core
open RPGGen.Engine.Shared

let rule =
    "You help run a D&D storybook game. A danger is somebody or something that threatens the heroes: an enemy, a creature, or a sound, a shape or a presence that the pages make menacing. You read the last two pages and what the player does next."

/// The wording that was measured (`spikes/waiting-dangers-383/ask.fsx`, step 1): a change needs a new measurement.
let question (earlier: string) (last: string) (here: string) (input: string) (acts: string list) (order: string list) =
    let meaning =
        Map
            [ "YES",
              "at the end of both pages the same danger hangs over the heroes, plainly seen or only heard, felt or told of, and now a hero deals with that danger: goes to it, looks or listens for it, asks about it, talks to it, holds it off, strikes at it, guards against it, hides from it or gets away from it"
              "NO",
              "anything else: the pages have no danger, only a dark place, bad weather, a gloomy mood, a riddle to solve, a strange sound far away or somebody who is afraid; or the danger is on one page only; or it is gone; or the heroes only do something else, such as study a thing, search, talk of other matters or help a friend, and leave the danger be" ]

    String.Join(
        "\n",
        [ yield $"The page before the last:\n{earlier}\n"
          yield $"The last page:\n{last}\n"
          yield $"Known to be here: {here}"
          yield $"The player now writes: {input}"
          yield! acts
          yield "Does a danger hang over the heroes on both pages, and does a hero deal with it now?"
          yield! QuestionPrompts.optionLines meaning order
          yield QuestionPrompts.oneWord order ]
    )

let private oneLine (text: string) = System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim()

let private here (world: World) =
    let people =
        World.present world
        |> List.filter (fun person -> not (List.contains person.Id world.Party || person.Tags.Contains "hidden"))
        |> List.map (fun person -> if person.Life = Dead then $"{person.Name} (dead)" else person.Name)

    if people.IsEmpty then "nobody but the heroes" else String.concat ", " people

let private isSure = Odds.allAtLeast 0.8 [ "YES"; "NO" ] "YES"

/// Does the page being written settle a danger? Surely, in both orders; no question on most pages. `world`: after the dice.
let settles
    (engine: Engine)
    (pages: Page list)
    (world: World)
    (input: string)
    (actions: PlannedAction list)
    (rolls: RollResult list)
    ct
    =
    task {
        match WaitingDangers.asked pages world actions rolls, List.rev pages with
        | (_ :: _ as acts), last :: earlier :: _ ->
            let acts = acts |> List.map (fun act -> $"{Slice.name world act.Actor}'s part: {oneLine act.Intent}")

            let ask =
                question (oneLine earlier.Narration) (oneLine last.Narration) (here world) (oneLine input) acts

            let! answers =
                askClosed engine "waitcheck" rule [ "YES"; "NO" ] isSure ask QuestionPrompts.yesNoOrders ct

            let sure = isSure (answers |> List.map fst)

            return
                sure,
                [ yield! answers |> List.map snd
                  yield marker "waitasked"
                  if sure then
                      yield marker "waitsettled" ]
        | _ -> return false, []
    }

/// The Resolver's note on a page that settles a danger, at the end of its request. `withheld`: the choices not offered.
let settleNote (withheld: string list) =
    let choices =
        [ "InTheOpen",
          "it comes out where they see it plainly. Who is the creature or person: somebody new, whom a small party could face. What says what they see. Choose it when they went to it, looked for it or called it out."
          "Gone",
          "when the page ends it is not there any more: it went away for good, or it proves to be nothing that can harm them. What says where it went or what it was. Choose it when they drove it off or talked it round, and also when the last pages held no true danger."
          "Waits",
          "when the page ends it is still there, but it lets them be: they can go on, or walk away from it. What says where it stays and what they now know of it. Choose it when it only turns away from them. This is the usual answer when they only guard, hide or get ready." ]
        |> List.filter (fst >> (fun name -> List.contains name withheld) >> not)
        |> List.map (fun (name, meaning) -> $"- {name}: {meaning}")
        |> String.concat "\n"

    $"\n\nTHIS PAGE SETTLES THE DANGER. The last pages left a danger hanging over the party, and now they have dealt with it, and it came out. Ending, before the Beat, is what becomes of it:\n{choices}\nWhat is one plain sentence, in the past tense, for the reader. The Beat then tells the same, and gives the player what they worked for. The danger does not attack and hurts nobody on this page. Do not end on another sign of it."

/// While the party is where a danger was settled: what became of it, for the Resolver and the storyteller.
let keptNote (world: World) =
    match WaitingDangers.settledHere world with
    | Some settled ->
        $"\n\nSETTLED on an earlier page: {settled.What} It makes no new sound, shape or shadow by itself, and it is not told again as unknown. It comes up only if the player's own words go to it."
    | None -> ""

/// The storyteller's note on the page that settles one.
let tellNote (ending: DangerEnd option) =
    match ending with
    | Some ending ->
        $"\n\nThis page settles the danger of the last pages. Tell this plainly, so that no reader can miss it: {WaitingDangers.what ending} Do not end the page on another sign of it."
    | None -> ""
