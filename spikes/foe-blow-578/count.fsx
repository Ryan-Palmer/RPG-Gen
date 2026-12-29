// #578, no model: `Damage` off a fight that is a being's blow, and which code rule finds it. Each different page once.
// Usage, after a build: dotnet fsi count.fsx (about eight minutes). `label` is one reader's hand reading of all the reasons.
#load "../story-bugs/saved.fsx"
open System.Collections.Generic
open System.Text.RegularExpressions
open RPGGen.Core
let label = // the hand classification, from cls.mjs
    let no = Regex(@"^(recoil|hit the|hit st|struck head|slipped|striking the marble|silt|heavy chest|struck stone|struck by a flying|the gondola|the oily|the violent|the blackened|stone shards|magical|arcane|impact with|slamming|smashed|fell|fall|tumbl|slid|stumb|scrape|cold|freez|collision|hard)")
    let yes = Regex(@"strike|attack|ambush|arrow|bolt|blade|bite|wolf|club|scimitar|spear|cudgel|baton|dagger|blow from|charge|pistol|thrown by|stone throw|creature|courier|dockworker|lurker")
    fun (reason: string) -> let r = reason.ToLowerInvariant() in not (no.IsMatch r) && yes.IsMatch r
let small = set [ "the"; "of"; "a"; "an"; "from"; "and"; "into"; "in"; "on"; "with"; "s"; "to"; "black"; "stone" ]
let words s = Pacing.words s |> Set.ofSeq |> fun w -> Set.difference w small
let seen = HashSet<string>()
let rows =
    [ for run, story in Saved.stories "I:/Repos/RPGGen/evals/runs" do
          for t in Saved.turns (run, story) do
              if t.Page.Round.IsNone && t.Before.Combat.IsNone && seen.Add(string t.Page.Number + t.Page.Narration) then
                  for op in t.Page.Requested do
                      match op with
                      | Damage(who, reason, severity, kind) when List.contains who t.After.Party && t.Page.Events |> List.exists (function Damaged(w, _, _, r, _) -> w = who && r = reason | _ -> false) ->
                          let here = t.After.Characters.Values |> Seq.filter (fun c -> not (List.contains c.Id t.After.Party) && c.Location = t.After.PartyLocation && c.Life = Alive) |> List.ofSeq
                          let r = words reason
                          let name = here |> List.exists (fun c -> not (Set.intersect r (words c.Name + words c.Concept)).IsEmpty)
                          let weapon = here |> List.exists (fun c -> c.Attacks |> List.exists (fun a -> not (Set.intersect r (words a.Name)).IsEmpty))
                          let sharp = (kind = Slashing || kind = Piercing)
                          let hostile = here |> List.filter Dangers.mayThreaten
                          run, t, reason, label reason, name, weapon, sharp, here, hostile
                      | _ -> () ]
let test title rule =
    let hit = rows |> List.filter rule
    let lab (_,_,_,l,_,_,_,_,_) = l
    printfn "%-46s catches %3d of %d blows, takes %d hazards: %A" title (hit |> List.filter lab |> List.length) (rows |> List.filter lab |> List.length) (hit |> List.filter (lab >> not) |> List.length) (hit |> List.filter (lab >> not) |> List.map (fun (_,_,r,_,_,_,_,_,_) -> r) |> List.distinct |> List.truncate 12)
test "name or concept of somebody here" (fun (_,_,_,_,n,_,_,_,_) -> n)
test "their attack's name" (fun (_,_,_,_,_,w,_,_,_) -> w)
test "slashing/piercing, somebody here" (fun (_,_,_,_,_,_,s,h,_) -> s && not h.IsEmpty)
test "slashing/piercing, anybody or not" (fun (_,_,_,_,_,_,s,_,_) -> s)
test "any of the three" (fun (_,_,_,_,n,w,s,h,_) -> n || w || (s && not h.IsEmpty))
printfn "missed by all three: %A" (rows |> List.choose (fun (_,_,r,l,n,w,s,h,_) -> if l && not (n || w || (s && not h.IsEmpty)) then Some r else None))
printfn "blows with an able Hostile foe here: %d" (rows |> List.filter (fun (_,_,_,l,_,_,_,_,f) -> l && not f.IsEmpty) |> List.length)
let fits (t: Saved.Turn) (f: Character list) = (f |> List.sumBy Encounter.xp) <= Dangers.limit t.After
printfn "  of them within the danger limit %d, within Low budget %d, Moderate %d, High %d" (rows |> List.filter (fun (_,t,_,l,_,_,_,_,f) -> l && not f.IsEmpty && fits t f) |> List.length) (rows |> List.filter (fun (_,t,_,l,_,_,_,_,f) -> l && not f.IsEmpty && (f |> List.sumBy Encounter.xp) <= Encounter.budget Low t.After) |> List.length) (rows |> List.filter (fun (_,t,_,l,_,_,_,_,f) -> l && not f.IsEmpty && (f |> List.sumBy Encounter.xp) <= Encounter.budget Moderate t.After) |> List.length) (rows |> List.filter (fun (_,t,_,l,_,_,_,_,f) -> l && not f.IsEmpty && (f |> List.sumBy Encounter.xp) <= Encounter.budget High t.After) |> List.length)
printfn "blows since 24 Dec:"
for run, t, r, l, n, w, s, h, f in rows do
    if l && run >= "20261224" then
        let party = t.Before.Party |> List.choose t.Before.Characters.TryFind
        let rolls = t.Page.Rolls |> List.choose (function Checked(a, c, _, _, ok) -> Some $"{c}:{ok}" | Contested(a, _, _, _, ok) -> Some $"contest:{ok}" | _ -> None)
        printfn "%s %s p%d | %s | n%b w%b s%b | foes xp %d limit %d | danger %A | rolls %A | %s" (run.Substring(0, 20)) t.Story t.Page.Number r n w s (f |> List.sumBy Encounter.xp) (Dangers.limit t.After) (t.Before.Notebook.Danger |> Option.map _.Stage) rolls (t.Page.Input.Substring(0, min 110 t.Page.Input.Length))
printfn "-----"
let attackWord (r: string) (h: Character list) =
    let r = Pacing.words r |> Set.ofSeq
    h |> List.exists (fun c -> c.Attacks |> List.exists (fun a -> a.Name <> "Bare Hands" && a.Name <> "Unarmed Strike" && not (Set.intersect r (Set.remove "light" (Pacing.words a.Name |> Set.ofSeq))).IsEmpty))
let owner (r: string) (h: Character list) =
    let owned = Regex.Matches(r.ToLowerInvariant(), @"([a-z\-]+)['’]s\b") |> Seq.map _.Groups[1].Value |> Set.ofSeq
    let full = r.ToLowerInvariant()
    h |> List.exists (fun c -> not (Set.intersect owned (words (c.Name + " " + c.Concept))).IsEmpty || (Cues.wholeWords [ Regex.Escape c.Name ]).IsMatch full)
let A = fun (_,_,r,_,_,_,_,h,_) -> attackWord r h
let B = fun (_,_,r,_,_,_,_,h,_) -> owner r h
let C = fun (_,_,_,_,_,_,s,h,_) -> s && not (List.isEmpty h)
test "A weapon word of somebody here" A
test "B name whole, or possessive" B
test "A or B" (fun x -> A x || B x)
test "A or B or sharp" (fun x -> A x || B x || C x)
let opens (t: Saved.Turn) (f: Character list) =
    not f.IsEmpty && fits t f && not (Dangers.heroDown t.Before) && f |> List.forall (fun x -> Dangers.suits t.After x.StatBlock && not (Dangers.isCast t.After x.Id)) && not (World.isAtOpenJob t.After) && not (StoryArc.closing t.After)
let isDown (t: Saved.Turn) r = t.Page.Events |> List.exists (function LifeChanged(w, (Down | Dead)) -> t.Page.Events |> List.exists (function Damaged(v, _, _, x, _) -> v = w && x = r | _ -> false) | _ -> false)
let count title sel rule =
    let c = rows |> List.filter (fun x -> rule x && (let (r,_,_,_,_,_,_,_,_) = x in sel r))
    let pages = c |> List.map (fun (_,t,_,_,_,_,_,_,_) -> t.Page.Narration) |> List.distinct |> List.length
    let why (t: Saved.Turn) (f: Character list) = if opens t f then "FAIR FIGHT" elif f.IsEmpty then "no able Hostile foe" elif Dangers.heroDown t.Before then "a hero is down" elif not (fits t f) then "too strong" else "cast, job, casters or closing"
    printfn "%s: %d on %d pages, hero down by it %d; %A; danger before: %A" title c.Length pages (c |> List.filter (fun (_,t,r,_,_,_,_,_,_) -> isDown t r) |> List.length) (c |> List.countBy (fun (_,t,_,_,_,_,_,_,f) -> why t f)) (c |> List.countBy (fun (_,t,_,_,_,_,_,_,_) -> match t.Before.Notebook.Danger with None -> "none" | Some d -> (string d.Stage).Split(' ')[0]))
let AB = fun x -> A x || B x
for title, sel in [ "all", (fun (_: string) -> true); "since 24 Dec", (fun r -> r >= "20261224"); "since #570 (28 Dec 04:50)", (fun r -> r >= "20261228-0450") ] do
    count ("A|B " + title) sel AB
    count ("labelled blows " + title) sel (fun (_,_,_,l,_,_,_,_,_) -> l)
