/// #535: on saved round pages, every order of a hero that may throw, drop or pick up a weapon: how it was planned, what
/// came of it, and what the hero does with the weapon on the next page. No model.
///   dotnet fsi spikes/thrown-535/count.fsx [orders]   prints counts; with "orders" each different order (eval runs only)
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let read (folder: string) =
    try
        Images.readSet (Path.Combine(folder, "pages.jsonl")) |> Result.toOption
    with _ ->
        None

let is (pattern: string) (text: string) = Regex.IsMatch(text, $@"\b(?:{pattern})\b", RegexOptions.IgnoreCase)
let throws = is @"throw\w*|threw|hurl\w*|toss\w*|fling\w*|flung|lob\w*|chuck\w*|launch\w*|cast\w* (?:his|her|their|the) (?:dagger|axe|spear)"
let drops = is @"drop\w*|let(?:s|ting)? go|let(?:s|ting)? (?:his|her|their|the) \w+ (?:fall|drop)|lay\w* down|puts? down|discard\w*|abandon\w*"
let picks = is @"pick\w*|retriev\w*|recover\w*|snatch\w*|grab\w*|scoop\w*|pull\w* .* (?:free|out)|wrench\w*"

let weaponsOf (world: World) owner =
    world.Items.Values
    |> Seq.filter (fun item -> item.Kind.IsWeapon && item.Holder = HeldBy owner && not (item.Tags.Contains "destroyed"))
    |> Seq.toList

let rows =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          if File.Exists(Path.Combine(folder, "pages.jsonl")) then
              for scenario, _, pages in read folder |> Option.defaultValue [] do
                  let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                  let steps = List.zip (List.truncate pages.Length worlds) pages

                  for index, (world, page) in List.indexed steps do
                      if page.Round.IsSome then
                          for order in page.Actions do
                              if List.contains order.Actor world.Party && not (List.contains order.Actor (page.Defaulted |> Option.defaultValue [])) then
                                  let kind = if throws order.Intent then "throw" elif drops order.Intent then "drop" elif picks order.Intent then "pick" else ""

                                  if kind <> "" then
                                      let own = weaponsOf world order.Actor
                                      let named = own |> List.filter (Cues.namesThing order.Intent)
                                      let rolls = page.Rolls |> List.filter (fun roll -> match roll with Attacked(who, _, _, _, _, _, _, _) | Closed(who, _, _) | Refused(who, _) | Skipped(who, _) | Unrolled who | Checked(who, _, _, _, _) | Contested(who, _, _, _, _) -> who = order.Actor | _ -> false)
                                      let what = rolls |> List.map (fun roll -> (string roll).Split([| ' '; '\n'; '(' |]).[0]) |> List.distinct |> String.concat "+"
                                      let used = match order.Kind with Attack(_, Some id) -> world.Items.TryFind id |> Option.map (fun item -> item.Kind.ToString()) |> Option.defaultValue "?" | Attack(_, None) -> "no weapon" | other -> (string other).Split([| ' '; '\n'; '(' |]).[0]
                                      let next =
                                          steps |> List.tryItem (index + 1) |> Option.filter (fun (_, page) -> page.Round.IsSome)
                                          |> Option.map (fun (_, page) -> page.Actions |> List.filter (fun other -> other.Actor = order.Actor) |> List.map _.Intent |> String.concat " / ")
                                          |> Option.defaultValue "-"
                                      {| Text = page.Narration; Kind = kind; Used = used; Intent = order.Intent; Input = page.Input; Named = named |> List.map _.Name; What = what; Next = next; Stack = named |> List.exists (fun item -> item.Quantity > 1) |} ]
    |> List.distinctBy (fun row -> row.Text, row.Intent)

for kind, some in rows |> List.groupBy _.Kind do
    printfn "%s: %d orders, %d different, %d name a weapon of their own, %d a stack" kind some.Length (some |> List.distinctBy _.Intent).Length (some |> List.filter (fun row -> not row.Named.IsEmpty)).Length (some |> List.filter _.Stack).Length
    for (used, what), own in some |> List.groupBy (fun row -> row.Used, row.What) |> List.sortByDescending (snd >> List.length) do
        printfn "   %4d  %s -> %s" own.Length used what

if fsi.CommandLineArgs |> Array.contains "orders" then
    for kind, some in rows |> List.groupBy _.Kind do
        printfn "\n== %s" kind
        for (intent, used), own in some |> List.groupBy (fun row -> row.Intent, row.Used) |> List.sortBy fst do
            printfn "%d | %s | %s | own %A | %s | next: %s" own.Length intent used own.Head.Named own.Head.What own.Head.Next
