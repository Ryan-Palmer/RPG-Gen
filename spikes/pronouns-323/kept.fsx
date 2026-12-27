// Run: dotnet fsi spikes/pronouns-323/kept.fsx <runs folder> <first day, yyyymmdd> [--misses]. No model.
// Do pages keep the pronouns that code gave a job's people, and those of the plan's? A sentence that names exactly one person of the story
// and has words of she or he only. "They" is not read: it may be anybody. --misses prints the sentences that disagree.
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
let tryChild (name: string) (n: JsonElement) = if n.ValueKind = JsonValueKind.Object then (match n.TryGetProperty name with | true, v -> Some v | _ -> None) else None
let items n = match n with Some (n: JsonElement) when n.ValueKind = JsonValueKind.Array -> List.ofSeq (n.EnumerateArray()) | _ -> []
let text name n = match tryChild name n with Some v when v.ValueKind = JsonValueKind.String -> string (v.GetString()) | _ -> ""
let rec strings (n: JsonElement) = match n.ValueKind with | JsonValueKind.String -> [ string (n.GetString()) ] | JsonValueKind.Array -> n.EnumerateArray() |> List.ofSeq |> List.collect strings | JsonValueKind.Object -> n.EnumerateObject() |> List.ofSeq |> List.collect (fun p -> strings p.Value) | _ -> []
let she, he = Regex(@"\b(she|her|hers|herself)\b", RegexOptions.IgnoreCase), Regex(@"\b(he|his|him|himself)\b", RegexOptions.IgnoreCase)
let results =
  [ for dir in Directory.EnumerateDirectories fsi.CommandLineArgs[1] do
      if String.CompareOrdinal(Path.GetFileName dir, fsi.CommandLineArgs[2]) >= 0 then
        for file in Directory.EnumerateFiles(dir, "pages.jsonl", SearchOption.AllDirectories) do
          let pages = File.ReadLines file |> Seq.filter (String.IsNullOrWhiteSpace >> not) |> Seq.map (fun l -> let r = (JsonDocument.Parse l).RootElement in tryChild "Page" r |> Option.defaultValue r) |> List.ofSeq
          let events = pages |> List.collect (fun p -> items (tryChild "Events" p) @ items (tryChild "Arced" p))
          let jobs = events |> List.choose (tryChild "HooksSeeded") |> List.collect strings |> Set.ofList
          let people = events |> List.choose (tryChild "CharacterCreated") |> List.map (fun c -> text "Name" c, text "Pronouns" c, (if text "Kind" c <> "NonPlayer" then "hero" elif jobs.Contains(text "Id" c) then "job" else "other")) |> List.distinct
          for page in pages do
            for s in Regex.Split(text "Narration" page, @"(?<=[.!?”""])\s+") |> Array.distinct do
              match people |> List.filter (fun (n, _, _) -> n <> "" && s.Contains n) with
              | [ name, p, origin ] ->
                  match she.IsMatch s, he.IsMatch s with
                  | true, false -> yield (origin, p, "she"), (name, s)
                  | false, true -> yield (origin, p, "he"), (name, s)
                  | _ -> ()
              | _ -> () ]
  |> List.distinct
for k, v in results |> List.groupBy fst |> List.sortBy fst do printfn "%A %d sentences, %d people" k v.Length (v |> List.map (snd >> fst) |> List.distinct).Length

if fsi.CommandLineArgs |> Array.contains "--misses" then
  for (origin, given, said), (name, sentence) in results do
    if given <> "" && given.ToLowerInvariant() <> said then printfn "%s, given %s, said %s: %s: %s" origin given said name sentence
