/// A whole page on which a body is searched (docs/design/after-fight-read.md).
module RPGGen.Engine.Tests.AfterFightPageTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private mira = CharacterId "mira"
let private corbin = CharacterId "corbin"

let private setup =
    let opened = Setup.opening Samples.compass |> Result.defaultWith (failwithf "%A")

    let bandit =
        CreateCharacter
            { Name = "Corbin"
              Pronouns = None
              Concept = "a bandit"
              Visual = "a bandit"
              Description = "a bandit"
              StatBlock = Some "bandit"
              Attitude = Hostile
              Place = Place "here"
              Carrying = [] }

    let context: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let _, met, _ = Decide.applyOps context (Evolve.fold Evolve.empty opened) [ bandit ]

    opened @ met @ [ LifeChanged(corbin, Dead) ]

[<Tests>]
let tests =
    testList
        "a body is searched"
        [ testTask "the storyteller and the summary have what is on it still; a page with no search has not" {
              let pages =
                  [ { NotebookPromptTests.blank 0 with
                        Events = setup
                        Narration = "Corbin lies dead in the rain." } ]

              let play (input: string) =
                  let act =
                      { Actor = mira
                        Intent = input
                        Kind = NoRoll "ordinary" }

                  FallenWordsTests.turnOn [] pages input [ act ] ignore

              let left = "Corbin's leather armor, light crossbow and scimitar are still there to be taken."
              let! (page: Page), _, (narrate: string), _ = play "Mira searches Corbin's body."
              Expect.stringContains narrate left "told"
              Expect.stringContains page.Summary left "kept for later pages"

              let! (page: Page), _, (narrate: string), _ = play "Mira looks out to sea."
              Expect.isFalse (narrate.Contains left || page.Summary.Contains left) "nobody searches"
          } ]
