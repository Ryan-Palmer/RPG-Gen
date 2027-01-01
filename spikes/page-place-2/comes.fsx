/// Every saved move by which the plot step put somebody beside the party (#573), and whether PagePlace would be asked there. No model.
/// Needs the code of commit d9b12106c (PagePlace, PagePlaceStep): the question is parked and its code is not in the app.
///   dotnet fsi spikes/page-place-2/comes.fsx <evening folders root | runs folder> <out.tsv, holds story text: keep it in .run>
#load "items.fsx"
open System
open System.IO
open RPGGen.Core
open Items
let root, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
// The moves are read from the page as saved; `items` takes them off.
let recorded =
    [ if root.TrimEnd([| (char 47); (char 92) |]).EndsWith "evening-stories" then
          for evening in Directory.GetDirectories root do
              let stories = Path.Combine(evening, "stories")
              for folder in (if Directory.Exists stories then Directory.GetDirectories stories else [||]) do
                  match RPGGen.Engine.Store.load (RPGGen.Engine.Store.StoriesRoot stories) (Path.GetFileName folder) with
                  | Ok story -> yield (Path.GetFileName evening, "1"), story.Pages
                  | Error _ -> ()
      else
          for run, story in Saved.stories root do
              yield (run, $"{story.Scenario}/{story.Seed}"), story.Pages ]
    |> List.collect (fun ((run, story), pages) ->
        [ for page in pages do
              let moved = page.Arced |> Option.defaultValue [] |> List.choose (function CharacterMoved(who, place) -> Some(who, place) | _ -> None)
              if not moved.IsEmpty then $"{run}\t{story}\t{page.Number}", moved ])
    |> Map.ofList
let mutable all, asked = 0, 0
let rows =
    [ for item in items root recorded.ContainsKey do
          let people = Beside.asked item.Pages |> List.map _.Id
          for who, place in recorded[item.Key] do
              if place = item.After.PartyLocation && List.contains who people then
                  all <- all + 1
                  let listed = PagePlace.choices item.Pages
                  if not listed.IsEmpty then
                      asked <- asked + 1
                      let last = List.last item.Pages
                      let person = item.After.Characters[who]
                      String.concat "\t"
                          [ item.Key; Id.location item.After.PartyLocation; Id.character who; Id.location person.Location
                            listed |> List.map (nameOf item.After) |> String.concat ","; clean last.Input; clean last.Narration ] ]
File.WriteAllLines(out, rows)
printfn "%d moves beside the party, PagePlace asked on %d" all asked
