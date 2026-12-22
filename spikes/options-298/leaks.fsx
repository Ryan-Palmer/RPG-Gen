// Run: build src/RPGGen.Eval, then `dotnet fsi spikes/options-298/leaks.fsx`. No model. Which hidden names the writer's
// request holds on the frozen pages, and on which of its lines (names and headings only).
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Server

let repo = Path.GetFullPath(__SOURCE_DIRECTORY__ + "/../..")

for set, folder in [ "options", "ask"; "options-blind", "options" ] do
    for item in OptionSet.load (Path.Combine(repo, "evals", "labelled", set + ".json")) do
        let story =
            OptionSet.storyAt (Store.StoriesRoot(Path.Combine(repo, "evals", folder))) item |> Result.defaultWith failwith

        let seen = PlayersView.seen story.Pages "" story.World
        let world = seen.World

        let hidden =
            [ for place in seen.Unknown do
                  yield "place", world.Locations[place].Name
              for character in world.Characters.Values do
                  if not (PlayersView.showsCharacter seen character.Id) then
                      yield "person", character.Name
              for thing in world.Items.Values do
                  if seen.ArcMade.Contains(EntityRef.Item thing.Id) && not (PlayersView.showsItem seen thing.Id) then
                      yield "thing", thing.Name ]

        for line in (Suggest.known (StoryView.ofStory story)).Split '\n' do
            for kind, name in hidden do
                if PlayersView.named name line then
                    printfn "%s: %s '%s' on the line starting '%s'" (OptionSet.id item) kind name (line.Substring(0, min 40 line.Length))
