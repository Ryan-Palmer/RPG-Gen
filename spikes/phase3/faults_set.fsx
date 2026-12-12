// #114 planted faults (docs/evals.md "Planted faults"): writes the frozen set evals/images/faults.json from the specs
// below and the frozen dev set. Build first; `dotnet fsi spikes/phase3/faults_set.fsx` (no model). Refuses to overwrite.
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Eval

let worktree = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))

let spec tag scenario character attribute kind changes : Faults.Spec =
    { Tag = tag; Scenario = scenario; Character = character; Attribute = attribute; Kind = kind; Changes = changes }

let specs =
    [ spec "f01" "bell-night" "ysolde" "sea-grey robes" "colour" [ ("sea-grey robes", "crimson robes") ]
      spec "f02" "bell-trouble" "ysolde" "silver anchor pendant" "removed" [ (", a silver anchor pendant", "") ]
      spec "f03" "bell-night" "ysolde" "woman" "sex" [ "tall woman", "tall man"; "at her hip", "at his hip" ]
      spec "f04" "bell-canals" "fenn" "long silver-blond hair" "colour" [ ("long silver-blond hair", "long jet-black hair") ]
      spec "f05" "bell-night" "fenn" "patched blue coat" "colour" [ ("patched blue coat", "patched red coat") ]
      spec "f06" "bell-trouble" "fenn" "leather satchel of books" "removed" [ (", a leather satchel of books", "") ]
      spec "f07" "bell-trouble" "gondolier" "holding a heavy oar" "swapped" [ ("holding a heavy oar", "holding a lantern") ]
      spec "f08" "bell-canals" "chapel-keeper" "eyes clouded by cataracts" "face" [ ("eyes clouded by cataracts", "clear bright blue eyes") ]
      spec "f09" "compass-shore" "bram" "close-cropped grey beard" "face" [ ("close-cropped grey beard", "clean-shaven face") ]
      spec "f10" "compass-woods" "bram" "blue tunic" "colour" [ ("blue tunic", "red tunic") ]
      spec "f11" "compass-shore" "bram" "round wooden shield" "removed" [ (", round wooden shield", "") ]
      spec "f12" "compass-shore" "mira" "green hooded cloak" "colour" [ ("green hooded cloak", "yellow hooded cloak") ]
      spec "f13" "compass-woods" "mira" "short copper-red hair" "colour" [ ("short copper-red hair", "short platinum-blonde hair") ]
      spec "f14" "compass-trouble" "mira" "halfling woman" "sex" [ "halfling woman", "halfling man"; "at her belt", "at his belt" ]
      spec "f15" "compass-woods" "mira" "dagger at her belt" "removed" [ (", dagger at her belt", "") ]
      spec "f16" "greyhollow-descent" "hilde" "warhammer" "swapped" [ ("a warhammer", "a longsword") ]
      spec "f17" "greyhollow-trouble" "hilde" "round shield bearing an anvil" "swapped" [ ("bearing an anvil", "bearing a red dragon") ]
      spec "f18" "greyhollow-descent" "pip" "green hooded jerkin" "colour" [ ("green hooded jerkin", "red hooded jerkin") ]
      spec "f19" "greyhollow-trouble" "pip" "wiry young man" "sex" [ "wiry young man", "wiry young woman"; "across his back", "across her back" ]
      spec "f20" "compass-woods" "fisherman" "heavy oilskin coat" "clothing" [ ("heavy oilskin coat", "sleeveless linen shirt") ]
      spec "f21" "bell-canals" "hooded-figure" "dark cloak" "colour" [ ("dark cloak", "white cloak") ] ]

let out = Faults.setFile worktree
if File.Exists out then failwith $"{out} exists: it is frozen"

match Images.storiesOf worktree (Images.FrozenSet "dev") |> Result.bind (fun stories -> Faults.plant "dev" stories specs) with
| Error error -> failwith error
| Ok set ->
    File.WriteAllText(out, JsonSerializer.Serialize(set, Runner.reportOptions))
    for portrait in set.Portraits do
        printfn "%-34s %s\n    %s" portrait.Story (portrait.Planted |> Option.map (fun p -> $"{p.Kind}: {p.Attribute}") |> Option.defaultValue "clean") portrait.Prompt
    printfn "%d portraits written to %s" set.Portraits.Length out
