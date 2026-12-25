/// The request that moves a clue to a new holder (#486, docs/design/clue-healing.md).
module RPGGen.Engine.HealPrompts

open System
open RPGGen.Core

/// What a carrier is, and the last two things that the pages said of them.
let private carrierLines (world: World) (pages: Page list) (carrier: Healing.Carrier) =
    let name = Healing.siteName world carrier.Site

    let about =
        match carrier.Site with
        | WithPerson id -> World.tryCharacter id world |> Option.map _.Description
        | OnThing id -> World.tryItem id world |> Option.map _.Description
        | AtPlace id -> world.Locations.TryFind id |> Option.map _.Description
        | Anywhere _ -> None
        |> Option.filter (String.IsNullOrWhiteSpace >> not)

    let said =
        pages
        |> List.collect (fun page -> page.Narration.ReplaceLineEndings(" ").Split(". ") |> List.ofArray)
        |> List.filter (PlayersView.named name)
        |> List.rev
        |> List.truncate 2
        |> List.rev

    [ yield $"- {Healing.siteId carrier.Site}: {name} ({carrier.Why})"
      match about with
      | Some words -> yield $"  {words}"
      | None -> ()
      for words in said do
          yield $"  A page said: {words.Trim().TrimEnd('.')}." ]

/// `world`: after `pages`.
let healUser (world: World) (pages: Page list) (loss: Healing.Loss) =
    let others =
        loss.Secret.Clues
        |> List.filter (fun clue -> clue.Text <> loss.Clue.Text)
        |> List.map (fun clue ->
            let found = if clue.FoundOn.IsSome then ", found already" else ""
            $"- {clue.Text} ({Healing.siteName world clue.Site}{found})")

    String.concat
        "\n"
        [ yield (Slice.stateSlice world pages).TrimEnd()
          yield ""
          yield "A CLUE HAS LOST ITS HOLDER."
          yield $"The secret behind it, which the party does not know: {loss.Secret.Truth}"
          yield $"The clue: {loss.Clue.Text}"
          yield
              $"It was with {Healing.siteName world loss.Clue.Site}, who or which {loss.How}. {loss.Left} The party has not had this clue."
          if not others.IsEmpty then
              yield "The other clues to the same secret:"
              yield! others
          yield ""
          yield "WHO OR WHAT CAN HOLD IT NOW:"
          yield! loss.Carriers |> List.collect (carrierLines world pages)
          yield ""
          yield "WRITE NOW: the clue again, for a new holder."
          yield
              "- Holder: the id of the one who could most naturally know it, or where it could most naturally be found."
          yield
              $"- Clue: one sentence: what the party would see, hear or be told there. It gives the party the same piece of knowledge as the old clue, in a way that fits the new holder. It does not state the secret outright. It agrees with what became of {Healing.siteName world loss.Clue.Site}, and with everything else the pages have said." ]
