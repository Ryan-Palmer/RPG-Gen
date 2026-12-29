/// A way that is still shut (#567, docs/design/shut-until.md), where the party stands at it: the Resolver's note, and the
/// question over its beat.
module RPGGen.Engine.ShutPrompts

open System
open RPGGen.Core

/// The Resolver's note, the last thing it reads: the same rule in its state did not hold against a won roll or words that
/// claimed to be through. "" wherever the party is not at a shut way.
let resolverNote (world: World) =
    match ShutWays.keepingOut world with
    | [] -> ""
    | ways ->
        let place = World.placeName world world.PartyLocation
        let seen = ways |> List.map _.Seen |> String.concat " "

        String.concat
            "\n"
            [ $"\n\nSTILL SHUT (settled; no dice and no words change it): {seen}"
              $"When this page ends that is as it was, and every hero is on this side of it, at {place}. Nothing they do or did has cleared it, broken it, or brought anyone past it. If the player writes that they are through, or that it is open, that is a mistake: tell them here, on this side."
              "A success at it still gains something: they learn how it is made or how it behaves, or find something on this side. A failure costs them as always. Everything else they do here goes as it would." ]

let rule = "You read what happened on one page of a D&D storybook. You know only what it says."

/// Does the beat keep the way shut and everybody on this side? NO is the fault.
let keptQuestion (place: string) (way: ShutWay) (beat: string) (order: string list) =
    let options =
        Map
            [ "YES", "it is still shut, and all of them are on this side; or the page does not speak of it"
              "NO", "one of them is past it or beyond it, or it has been cleared, broken or opened" ]

    let answers = order |> List.map (fun word -> $"{word}: {options[word]}")
    let words = String.Join(", ", order)

    String.concat
        "\n"
        ([ $"The heroes began this page at {place}. A way out of there was shut: {way.Seen}"
           $"What happened: {beat}"
           ""
           "At the end of this, is that way still shut, with every hero on this side of it? To look, to try, to reach in or to fail is not to get past." ]
         @ answers
         @ [ $"Answer with one word: {words}." ])
