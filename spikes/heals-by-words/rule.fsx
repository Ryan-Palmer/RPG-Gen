// What stood behind each loose Heal of a hero, and what the rule of docs/design/heals-by-words.md would do.
// dotnet fsi rule.fsx <runs>
#load "saved.fsx"
open RPGGen.Core
open Saved

let pages = runs fsi.CommandLineArgs[1]
/// After #250 (paid care) and #333 (a cast that the words name): the game as it is now.
let isNow (saved: Saved) = System.String.CompareOrdinal(saved.Run, "20261223-190000") >= 0
let isStory (saved: Saved) = saved.Key.Contains "/" && not (saved.Run.Contains "hunt")

let heals (saved: Saved) = accepted saved.Page |> List.choose (function Heal(who, why, size) when List.contains who saved.Before.Party -> Some(who, why, size) | _ -> None)
let hero (saved: Saved) who = List.contains who saved.Before.Party
let wonBy (saved: Saved) check =
    saved.Page.Rolls |> List.exists (function Checked(actor, kind, _, _, true) -> hero saved actor && check kind | _ -> false)
let wonMedicine saved = wonBy saved (function SkillCheck Medicine -> true | _ -> false)
/// A healing potion that a hero held is used up on the page.
let potionUsed (saved: Saved) =
    saved.Page.Events |> List.exists (function
        | ItemDestroyed(id, _) | QuantitySet(id, _) ->
            saved.Before.Items.TryFind id |> Option.exists (fun item ->
                (Rulings.potionHealing item).IsSome && (match Denials.holderOf saved.Before Set.empty (Id.item id) with Some who -> hero saved who | None -> false))
        | _ -> false)
let rested (saved: Saved) = saved.Page.Actions |> List.exists _.Kind.IsTakeRest
let allDown (saved: Saved) = saved.Before.Party |> List.forall (fun who -> not (Sheet.canAct saved.Before.Characters[who]))
let namesOther (saved: Saved) (why: string) =
    saved.Before.Characters.Values |> Seq.exists (fun person -> not (hero saved person.Id) && Cues.namesSomeone person.Name (Id.character person.Id) why)
let namesFeature (why: string) = Features.usable |> List.exists (fun feature -> why.Contains(feature.Name, System.StringComparison.OrdinalIgnoreCase))

let behind (saved: Saved) =
    let _, why, _ = (heals saved).Head
    if accepted saved.Page |> List.exists _.IsTendWound then "beside paid care"
    elif potionUsed saved then "a potion used up"
    elif rested saved then (if wonMedicine saved then "a rest, and a won Medicine roll" else "a rest, no won roll")
    elif wonMedicine saved then "a won Medicine roll"
    elif Spellcasting.namesHealing why then "a healing spell named, none cast"
    elif namesFeature why then "a feature named, none used"
    elif namesOther saved why then "somebody else's care, unpaid"
    elif allDown saved then "nobody could act"
    elif wonBy saved (fun _ -> true) then "another won roll"
    else "words alone"

let passes saved = potionUsed saved || wonMedicine saved

let table name (some: Saved list) =
    let healed = some |> List.filter (heals >> List.isEmpty >> not)
    printfn $"\n## {name}: {some.Length} pages, {healed.Length} with a loose Heal, {healed |> List.filter passes |> List.length} pass the rule"
    for why, group in healed |> List.groupBy behind |> List.sortByDescending (snd >> List.length) do
        let full = group |> List.filter (heals >> List.exists (fun (_, _, size) -> size = Full)) |> List.length
        let texts = group |> List.distinctBy _.Page.Input |> List.length
        printfn $"  {why}: {group.Length} pages, {texts} different lines, {full} Full; pass {group |> List.filter passes |> List.length}; fight {group |> List.filter _.Page.Round.IsSome |> List.length}"

table "stories, all" (pages |> List.filter isStory)
table "stories, as the game is now" (pages |> List.filter (fun saved -> isStory saved && isNow saved))
table "sets and hunts, all" (pages |> List.filter (isStory >> not))
table "sets and hunts, as the game is now" (pages |> List.filter (fun saved -> not (isStory saved) && isNow saved))

let med = pages |> List.filter wonMedicine
let hurt (saved: Saved) = saved.Before.Party |> List.exists (fun who -> let hp = saved.Before.Characters[who].Hp in hp.Current < hp.Max)
let medHurt = med |> List.filter hurt
printfn $"\nwon Medicine rolls: {med.Length} pages, {medHurt.Length} with a hurt hero, {medHurt |> List.filter (heals >> List.isEmpty >> not) |> List.length} of those with a loose Heal"
let now = medHurt |> List.filter isNow
printfn $"  as the game is now: {now.Length}, {now |> List.filter (heals >> List.isEmpty >> not) |> List.length}"
printfn "\nrefused by the rule in stories, as the game is now:"
for saved in pages |> List.filter (fun saved -> isStory saved && isNow saved && not (heals saved).IsEmpty && not (passes saved)) do printfn $"  {saved.Run} {saved.Key}: {behind saved}"
printfn "\nstory pages by name of cause, refused, all:"
for saved in pages |> List.filter (fun saved -> isStory saved && not (heals saved).IsEmpty && not (passes saved)) do printfn $"  {saved.Run} {saved.Key}: {behind saved}"
let amounts = pages |> List.collect (fun saved -> if (heals saved).IsEmpty || not (passes saved) then [] else saved.Page.Events |> List.choose (function Healed(who, amount, _) when hero saved who -> Some amount | _ -> None))
printfn $"\nhit points given where the rule passes: median {List.item (amounts.Length / 2) (List.sort amounts)}, most {List.max amounts}"
