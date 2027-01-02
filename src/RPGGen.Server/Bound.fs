/// "Bind this book": the whole story as one printable HTML document, from the StoryView only (never the raw log).
/// A title page with the frontispiece, a contents page, each page as a spread (plate; the action as a heading; the
/// dice as marginal notes; the narration with a drop cap), the party's sheets at the back and the SRD attribution.
///
/// Every string from the story is escaped by `render` (model output is never markup); only the hand-written
/// stylesheet, script and ornaments below are `Trusted`. Pictures are referenced, not inlined: a plate is ~1.7 MB, so
/// data URIs would make a long story's book tens of megabytes. The served book points at /story-files; the folder
/// export (`zip`) holds book.html beside the pictures it shows, under the same relative paths as the story folder.
module RPGGen.Server.Bound

open System
open System.Globalization
open System.IO
open System.IO.Compression
open System.Security.Cryptography
open System.Text
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Server.StoryView

// ---------- A small HTML tree that escapes on output ----------

/// Text for HTML text and attribute values: & < > " ' all escaped.
let escape (text: string) =
    text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;")

type Node =
    | Element of tag: string * attributes: (string * string) list * children: Node list
    | Text of string
    /// Hand-written markup from this file only (stylesheet, script, ornaments); never story text.
    | Trusted of string

let private voidTags = set [ "img"; "meta" ]

let rec render (node: Node) : string =
    match node with
    | Text text -> escape text
    | Trusted markup -> markup
    | Element(tag, attributes, children) ->
        let attributeText =
            attributes |> List.map (fun (name, value) -> $" {name}=\"{escape value}\"") |> String.concat ""

        if voidTags.Contains tag then
            $"<{tag}{attributeText}>"
        else
            $"<{tag}{attributeText}>{children |> List.map render |> String.concat String.Empty}</{tag}>"

/// An element with a class.
let private block (tag: string) (className: string) (children: Node list) =
    Element(tag, [ "class", className ], children)

let private plain (tag: string) (text: string) = Element(tag, [], [ Text text ])

// ---------- Words and numbers ----------

/// A signed number for the reader, with a true minus sign (−). Model input (StoryView.playersSheet, Prompts) keeps the
/// ASCII hyphen, so the prompts never change for typography (#195, 16 Dec).
let private signed (value: int) = if value >= 0 then $"+{value}" else $"−{-value}"

/// Narration as paragraphs (blank lines separate them), as the storybook page splits it.
let paragraphs (text: string) =
    Regex.Split(text, @"\n\s*\n")
    |> Array.map _.Trim()
    |> Array.filter (fun paragraph -> paragraph <> "")
    |> Array.toList

// ---------- Pictures ----------

let private plainSegment (segment: string) =
    segment <> ""
    && segment <> "."
    && segment <> ".."
    && segment
       |> Seq.forall (fun letter -> Char.IsAsciiLetterOrDigit letter || letter = '-' || letter = '_' || letter = '.')

let private pictureExtensions = set [ ".png"; ".jpg"; ".jpeg"; ".webp" ]

/// A picture path from the log, if it is a plain relative path ("pages/3.png"): no root, scheme, backslash or "..".
let plainPath (path: string) =
    if
        pictureExtensions.Contains(Path.GetExtension(path).ToLowerInvariant())
        && path.Split '/' |> Array.forall plainSegment
    then
        Some path
    else
        None

let private onDiskPath (folder: string) (relative: string) =
    Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar))

/// The story's pictures as the book shows them: a plain path whose file is in the story folder becomes its `source`;
/// anything else (not drawn, torn out, or not a plain path) is None, and the book shows no picture there.
let onDisk (folder: string) (source: string -> string) (path: string) : string option =
    plainPath path |> Option.filter (onDiskPath folder >> File.Exists) |> Option.map source

/// A relative path with each segment URL-encoded.
let private encoded (relative: string) = relative.Split '/' |> Array.map Uri.EscapeDataString |> String.concat "/"

/// Where the running server serves a story's picture.
let servedSource (storyId: string) (relative: string) =
    $"/story-files/{Uri.EscapeDataString storyId}/{encoded relative}"

// ---------- The parts of the book ----------

/// A rule with a small flower in the middle (as the storybook's fleuron).
let private fleuron =
    Trusted
        """<svg class="fleuron" viewBox="0 0 240 20" aria-hidden="true"><path d="M4 10h92M144 10h92" stroke="currentColor" stroke-width=".8"/><path d="M30 10h66M144 10h66" stroke="currentColor" stroke-width="2.2" stroke-dasharray="0 6" stroke-linecap="round"/><path d="M120 3c4 4 4 10 0 14-4-4-4-10 0-14Z" fill="currentColor"/></svg>"""

/// The vine that runs down beside a chapter's illuminated initial (#39), as the storybook's `icons.vine`.
let private vine =
    Trusted
        """<svg class="vine" viewBox="0 0 24 160" aria-hidden="true"><path d="M12 2C3 20 21 38 12 58S3 96 12 116s8 30 0 42" fill="none" stroke="currentColor" stroke-width="1.6"/><g fill="currentColor"><path d="M13 22c6-7 10-5 10-1-4 3-7 3-10 1Z"/><path d="M11 46c-6-7-10-5-10-1 4 3 7 3 10 1Z"/><path d="M13 76c6-7 10-5 10-1-4 3-7 3-10 1Z"/><path d="M11 104c-6-7-10-5-10-1 4 3 7 3 10 1Z"/><path d="M13 132c6-7 10-5 10-1-4 3-7 3-10 1Z"/></g><g fill="#9c2c1c"><circle cx="12" cy="3" r="2.4"/><circle cx="5" cy="62" r="1.8"/><circle cx="19" cy="90" r="1.8"/><circle cx="6" cy="120" r="1.8"/><circle cx="12" cy="157" r="2"/></g></svg>"""

let private image (source: string) (alt: string) = Element("img", [ "src", source; "alt", alt ], [])

let private date (created: DateTimeOffset) = created.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)

let private titlePage (pictures: string -> string option) (view: StoryView) =
    let frontispiece =
        view.Pages
        |> List.tryFind (fun page -> page.Number = 0)
        |> Option.bind _.Image
        |> Option.bind pictures

    let party = view.Party |> List.map _.Name

    Element(
        "section",
        [ "class", "leaf title-page"; "id", "title" ],
        [ match frontispiece with
          | Some source -> block "figure" "frontispiece" [ image source $"Frontispiece: {view.Header.Title}" ]
          | None -> fleuron
          Element("h1", [ "class", "book-title" ], [ Text view.Header.Title ])
          if not party.IsEmpty then
              block "p" "company-line" [ Text $"Being the adventures of {Names.joinAnd party}" ]
          block "p" "begun" [ Text $"Begun {date view.Header.Created}" ] ]
    )

/// What the player wrote for the page, as the book shows it.
let private headingOf (view: StoryView) (page: Page) =
    view.Journal
    |> List.tryFind (fun entry -> entry.Number = page.Number)
    |> Option.map _.Input
    |> Option.defaultValue page.Input

let private pageTitle (view: StoryView) (page: Page) =
    if page.Number = 0 then view.Header.Title else headingOf view page

let private contents (view: StoryView) =
    let entryIn (className: string) (target: string) (number: string) (title: string) (summary: string) =
        Element(
            "li",
            (if className = "" then [] else [ "class", className ]),
            [ Element(
                  "a",
                  [ "href", $"#{target}" ],
                  [ block "span" "entry-number" [ Text number ]
                    block "span" "entry-title" [ Text title ]
                    if summary <> "" then
                        block "span" "entry-summary" [ Text summary ] ]
              ) ]
        )

    let entry = entryIn ""

    // "the opening", "page 7", "the opening to page 6", "pages 7 to 12" (as the Journal's contents).
    let pagesWord (chapter: Chapters.ChapterView) =
        match chapter.First, chapter.Last with
        | 0, 0 -> "the opening"
        | first, last when first = last -> $"page {first}"
        | 0, last -> $"the opening to page {last}"
        | first, last -> $"pages {first} to {last}"

    Element(
        "section",
        [ "class", "leaf contents"; "id", "contents" ],
        [ plain "h2" "Contents"
          block
              "ol"
              "contents-list"
              [ for page in view.Pages do
                    match Chapters.beginningOn view.Chapters page.Number with
                    | Some chapter ->
                        entryIn
                            "contents-chapter"
                            $"chapter-{chapter.Number}"
                            $"Chapter {ChapterTitles.roman chapter.Number}"
                            chapter.Title
                            (pagesWord chapter)
                    | None -> ()

                    entry
                        $"page-{page.Number}"
                        (if page.Number = 0 then "Here begins" else string page.Number)
                        (pageTitle view page)
                        page.Summary
                if not view.Party.IsEmpty then
                    entry "company" "" "The Company" (Names.joinAnd (view.Party |> List.map _.Name))
                entry "colophon" "" "A note on the rules" "" ] ]
    )

let private outcomeWords =
    Map
        [ "success", "Success"
          "failure", "Failure"
          "hit", "Hit"
          "critical", "Critical hit"
          "miss", "Miss"
          "win", "Wins"
          "loss", "Loses" ]

/// "1 + 2 + 3 = 6, " for a heal whose dice are known; "" for one whose dice are not, or one die that says it all.
let private healingSum (roll: RollView) =
    let parts = roll.Faces |> List.map string |> String.concat " + "

    let modifier =
        if roll.Modifier = 0 then ""
        elif roll.Modifier > 0 then $" + {roll.Modifier}"
        else $" − {-roll.Modifier}"

    match roll.Faces with
    | [] -> ""
    | [ _ ] when roll.Modifier = 0 -> $"rolled {roll.Total}, "
    | _ -> $"{parts}{modifier} = {roll.Total}, "

/// "5 + 3 + 2 = 10" for damage dice and what is added to them.
let private diceSum (dice: RolledDice list) =
    let faces = dice |> List.collect _.Faces
    let modifier = dice |> List.sumBy _.Modifier
    let parts = faces |> List.map string |> String.concat " + "

    let added =
        if modifier = 0 then ""
        elif modifier > 0 then $" + {modifier}"
        else $" − {-modifier}"

    if faces.Length = 1 && modifier = 0 then parts else $"{parts}{added} = {List.sum faces + modifier}"

/// What a hit did, with its dice when the log has them; their sum differs where something took from the blow.
let private harmDone (roll: RollView) (amount: int) =
    match roll.DamageDice with
    | Some dice ->
        let thrown = dice |> List.sumBy (fun group -> List.sum group.Faces + group.Modifier)

        if thrown = amount then $"{diceSum dice} damage" else $"{diceSum dice} rolled, {amount} damage"
    | None -> $"{amount} damage"

/// One roll as a marginal note: "Mira, Stealth check: 14 +5 = 19 against DC 15. Success."
let private note (roll: RollView) =
    if roll.Outcome = "refused" then
        block
            "p"
            "note outcome-refused"
            [ block "span" "note-who" [ Text roll.Who ]
              Text $""" cannot: {roll.Reason |> Option.defaultValue "it cannot be done"}. """ ]
    elif roll.Outcome = "skipped" || roll.Outcome = "closed" then
        // A round page's lost or spent turn (#95): no dice.
        block
            "p"
            $"note outcome-{roll.Outcome}"
            [ block "span" "note-who" [ Text roll.Who ]
              Text $""" {roll.What}{roll.Reason |> Option.map (sprintf " (%s)") |> Option.defaultValue ""}. """ ]
    elif roll.Outcome = "harm" then
        let harm =
            match roll.Damage with
            | Some amount -> harmDone roll amount
            | None -> $"""{roll.DamageDice |> Option.map diceSum |> Option.defaultValue ""} damage"""

        block "p" "note outcome-harm" [ block "span" "note-who" [ Text roll.Who ]; Text $""", {roll.What}: {harm}. """ ]
    elif roll.Faces.IsEmpty && roll.DamageDice.IsSome then
        // Darts, which roll no d20.
        block
            "p"
            $"note outcome-{roll.Outcome}"
            [ block "span" "note-who" [ Text roll.Who ]
              Text $" {roll.What}: "
              block
                  "span"
                  "verdict"
                  [ Text $"""{roll.Damage |> Option.map (harmDone roll) |> Option.defaultValue ""}.""" ] ]
    elif roll.Outcome = "healed" then
        block
            "p"
            "note outcome-healed"
            [ block "span" "note-who" [ Text roll.Who ]
              Text $" {roll.What}: {healingSum roll}{roll.Regained |> Option.defaultValue 0} HP back. " ]
    elif roll.Outcome = "initiative" then
        block
            "p"
            "note outcome-initiative"
            [ block "span" "note-who" [ Text roll.Who ]
              Text $", initiative: {roll.Kept} {signed roll.Modifier} = {roll.Total}. " ]
    else
        let faces =
            match roll.Faces with
            | [ _ ]
            | [] -> ""
            | many -> $""" (rolled {many |> List.map string |> String.concat " and "})"""

        let verdict = outcomeWords.TryFind roll.Outcome |> Option.defaultValue roll.Outcome

        // "DC 15" and "AC 13" read "against DC 15"; a contest's "vs 12" stands alone.
        let against = if roll.Against.StartsWith "vs" then roll.Against else $"against {roll.Against}"

        let damage =
            match roll.Damage with
            | Some amount -> $", {harmDone roll amount}"
            | None -> ""

        block
            "p"
            $"note outcome-{roll.Outcome}"
            [ block "span" "note-who" [ Text roll.Who ]
              Text $", {roll.What}: {roll.Kept} {signed roll.Modifier} = {roll.Total}{faces} {against}. "
              block "span" "verdict" [ Text $"{verdict}{damage}." ] ]

let private plate (pictures: string -> string option) (page: Page) =
    let picture = page.Image |> Option.bind pictures
    let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""

    [ match picture, page.Shot with
      | Some source, _ -> block "figure" "plate" [ image source shot ]
      | None, Some shot ->
          block
              "figure"
              "plate unengraved"
              [ block "p" "plate-shot" [ Text shot.Shot ]; block "p" "plate-note" [ Text "Plate not engraved" ] ]
      | None, None -> fleuron
      block
          "p"
          "plate-caption"
          [ block "span" "plate-number" [ Text $"Plate {ChapterTitles.roman page.Number}." ]
            Text $" {page.Summary}" ] ]

/// A round's rolls in runs of one turn each (initiative first, as its own run), in the order rolled.
let private turns (rolls: RollView list) =
    rolls
    |> List.fold
        (fun runs (roll: RollView) ->
            match runs with
            | (turn, run) :: earlier when turn = roll.Turn -> (turn, roll :: run) :: earlier
            | _ -> (roll.Turn, [ roll ]) :: runs)
        []
    |> List.rev
    |> List.map (fun (turn, run) -> turn, List.rev run)

/// A round page's margin: the initiative, then each turn's notes, foes' set apart by their side.
let private roundNotes (rolls: RollView list) =
    turns rolls
    |> List.map (fun (turn, run) ->
        match turn with
        | None -> block "div" "turn turn-initiative" (block "p" "turn-head" [ Text "Initiative" ] :: List.map note run)
        | Some _ ->
            let side = run.Head.Side |> Option.defaultValue "party"
            block "div" $"turn turn-{side}" (List.map note run))

/// "Round 2" over a round page's action, and the order of battle as the page ends.
let private roundHead (dice: PageDice) =
    match dice.Round with
    | None -> []
    | Some round ->
        [ block "p" "round-head" [ Text $"Round {round}" ]
          match dice.Order with
          | Some order when not order.IsEmpty ->
              block
                  "p"
                  "order-of-battle"
                  [ Text "Order of battle: "
                    Text(
                        order
                        |> List.map (fun combatant ->
                            let distance = combatant.Zone |> Option.map (sprintf ", %s") |> Option.defaultValue ""
                            $"{combatant.Name} ({combatant.Health}{distance})")
                        |> String.concat ", "
                    ) ]
          | _ -> () ]

let private spread (pictures: string -> string option) (view: StoryView) (page: Page) =
    let opening = page.Number = 0
    let dice = view.Dice |> List.tryFind (fun dice -> dice.Number = page.Number)
    let rolls = dice |> Option.map _.Rolls |> Option.defaultValue []
    let round = dice |> Option.bind _.Round

    let heading =
        if opening then
            Element(
                "h2",
                [ "class", "action opening" ],
                [ block "span" "chapter" [ Text "Here begins" ]; Text view.Header.Title ]
            )
        else
            Element("h2", [ "class", "action" ], [ Text(headingOf view page) ])

    let chapter = Chapters.beginningOn view.Chapters page.Number

    // A chapter's first page: its number and title, and an illuminated initial with a vine beside it (#39).
    let chapterHead =
        chapter
        |> Option.map (fun chapter ->
            Element(
                "p",
                [ "class", "chapter-head"; "id", $"chapter-{chapter.Number}"; "role", "heading"; "aria-level", "2" ],
                [ block "span" "chapter-number" [ Text $"Chapter {ChapterTitles.roman chapter.Number}" ]
                  block "span" "chapter-name" [ Text chapter.Title ] ]
            ))
        |> Option.toList

    // What was bought and sold on the page (#328).
    let ledger =
        view.Journal
        |> List.filter (fun entry -> entry.Number = page.Number)
        |> List.collect _.Deals
        |> List.map (fun deal -> block "p" "ledger" [ Text $"At {deal.Trader}'s counter: {deal.Line}" ])

    let narration =
        block
            "div"
            "narration"
            [ if chapter.IsSome then
                  vine
              yield! paragraphs page.Narration |> List.map (fun paragraph -> Element("p", [], [ Text paragraph ]))
              yield! ledger ]

    let classes =
        [ "leaf spread"
          if opening then
              "opening"
          if chapter.IsSome then
              "chapter-start" ]
        |> String.concat " "

    Element(
        "section",
        [ "class", classes; "id", $"page-{page.Number}" ],
        [ if not opening then
              block "div" "verso" (plate pictures page)
          block
              "div"
              "recto"
              [ yield! dice |> Option.map roundHead |> Option.defaultValue []
                if not opening then
                    yield! chapterHead
                heading
                if opening then
                    yield! chapterHead
                if rolls.IsEmpty then
                    block "div" "page-body" [ narration ]
                else
                    block
                        "div"
                        "page-body with-dice"
                        [ narration
                          Element(
                              "aside",
                              [ "class", "marginalia"; "aria-label", "The dice" ],
                              if round.IsSome then roundNotes rolls else rolls |> List.map note
                          ) ]
                block "p" "folio" [ Text(if opening then "" else string page.Number) ] ] ]
    )

let private equippedWord (item: ItemView) =
    match item.Category with
    | "armor"
    | "shield" -> "worn"
    | _ -> "in hand"

let private gearLine (item: ItemView) =
    Element(
        "li",
        [ "class", $"gear-{item.Category}" ],
        [ Text item.Name
          if item.Quantity > 1 then
              Text $" ×{item.Quantity}"
          if item.Equipped then
              block "span" "equipped" [ Text $" ({equippedWord item})" ]
          match item.Worth with
          | Some value -> Text $", worth {Gold.words value}"
          | None -> ()
          match item.Inside with
          | Some container -> block "span" "inside" [ Text $" in the {container}" ]
          | None -> () ]
    )

let private sheet (pictures: string -> string option) (character: MemberView) =
    let initial = character.Name |> Seq.tryHead |> Option.map string |> Option.defaultValue "?"

    let calling =
        [ character.ClassName |> Option.map (fun name -> $"{name}, level {character.Level}")
          character.Animal |> Option.map _.Attack
          Some character.Concept |> Option.filter (fun concept -> concept <> "") ]
        |> List.choose id
        |> String.concat " · "

    let hitPoints =
        if character.HpTemp > 0 then
            $"{character.Hp} of {character.HpMax} (+{character.HpTemp})"
        else
            $"{character.Hp} of {character.HpMax}"

    let vitals =
        [ "Hit points", hitPoints
          "Armour class", string character.ArmorClass
          "Proficiency", signed character.Proficiency
          if character.Animal.IsNone then
              "Purse", Gold.words character.Purse
          if character.Life <> "alive" then
              "State", character.Life
          if not character.Conditions.IsEmpty then
              "Conditions", String.concat ", " character.Conditions
          if character.Exhaustion > 0 then
              "Exhaustion", string character.Exhaustion ]

    Element(
        "article",
        [ "class", $"sheet life-{character.Life}"; "id", $"sheet-{character.Id}" ],
        [ match character.Portrait |> Option.bind pictures with
          | Some source -> block "figure" "portrait" [ image source $"Portrait of {character.Name}" ]
          | None -> Element("div", [ "class", "portrait cameo"; "aria-hidden", "true" ], [ Text initial ])
          block
              "div"
              "sheet-body"
              [ plain "h3" character.Name
                if calling <> "" then
                    block "p" "calling" [ Text calling ]
                if character.Description <> "" then
                    block "p" "description" [ Text character.Description ]
                block
                    "dl"
                    "vitals"
                    (vitals |> List.collect (fun (term, value) -> [ plain "dt" term; plain "dd" value ]))
                block
                    "div"
                    "abilities"
                    [ for ability in character.Abilities ->
                          Element(
                              "div",
                              [ "class", (if ability.Save then "ability save" else "ability"); "title", ability.Name ],
                              [ block "span" "ability-key" [ Text ability.Key ]
                                block "span" "ability-score" [ Text(string ability.Score) ]
                                block "span" "ability-modifier" [ Text(signed ability.Modifier) ] ]
                          ) ]
                let saves = character.Abilities |> List.filter _.Save |> List.map _.Name

                if not saves.IsEmpty then
                    block
                        "p"
                        "saves"
                        [ block "span" "label" [ Text "Saving throws: " ]; Text(String.concat ", " saves) ]

                if not character.Skills.IsEmpty then
                    block
                        "p"
                        "skills"
                        [ block "span" "label" [ Text "Skills: " ]
                          Text(
                              character.Skills
                              |> List.map (fun skill ->
                                  let expertise = if skill.Expertise then " (expertise)" else ""
                                  $"{skill.Name} {signed skill.Bonus}{expertise}")
                              |> String.concat ", "
                          ) ]

                if not character.Items.IsEmpty then
                    block
                        "div"
                        "gear"
                        [ block "p" "label" [ Text "Gear" ]
                          block "ul" "gear-list" (character.Items |> List.map gearLine) ] ] ]
    )

let private company (pictures: string -> string option) (view: StoryView) =
    Element(
        "section",
        [ "class", "leaf company"; "id", "company" ],
        [ plain "h2" "The Company"; yield! view.Party |> List.map (sheet pictures) ]
    )

let private link (address: string) = Element("a", [ "href", address ], [ Text address ])

/// The attribution the SRD 5.2.1 asks for (CC-BY-4.0), word for word from its first page.
let attribution =
    [ Text
          "This work includes material from the System Reference Document 5.2.1 (“SRD 5.2.1”) by Wizards of the Coast LLC, available at "
      link "https://www.dndbeyond.com/srd"
      Text ". The SRD 5.2.1 is licensed under the Creative Commons Attribution 4.0 International License, available at "
      link "https://creativecommons.org/licenses/by/4.0/legalcode"
      Text "." ]

let private colophon =
    Element(
        "section",
        [ "class", "leaf colophon"; "id", "colophon" ],
        [ plain "h2" "A note on the rules"
          block
              "p"
              "colophon-text"
              [ Text "Written by playing, with RPGGen. The dice fell by the rules of the SRD 5.2.1." ]
          block "p" "attribution" attribution
          fleuron ]
    )

// ---------- The document ----------

let private stylesheet =
    match typeof<Node>.Assembly.GetManifestResourceStream "RPGGen.Server.Bound.css" with
    | null -> failwith "Bound.css is not embedded in the server assembly"
    | stream ->
        use reader = new StreamReader(stream)
        reader.ReadToEnd()

/// The page's only script: the print button.
let private script =
    """document.getElementById("print-book")?.addEventListener("click", () => window.print());"""

/// Content-Security-Policy for the served book: no scripts but the one above, no requests but its own pictures.
let policy =
    let hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes script))

    $"default-src 'none'; img-src 'self'; style-src 'unsafe-inline'; script-src 'sha256-{hash}'; base-uri 'none'; form-action 'none'"

/// How the book is made: where its pictures are, and the folder export's address when the server offers one.
type Binding =
    { Pictures: string -> string option
      Download: string option }

let private toolbar (download: string option) =
    Element(
        "nav",
        [ "class", "toolbar"; "aria-label", "Binding" ],
        [ Element("button", [ "type", "button"; "id", "print-book" ], [ Text "Print, or save as PDF" ])
          match download with
          | Some address ->
              Element("a", [ "class", "download"; "href", address; "download", "" ], [ Text "Save as a folder (.zip)" ])
          | None -> ()
          block "span" "hint" [ Text "Choose A4 or Letter in the print dialog." ] ]
    )

/// The whole book as one HTML document.
let document (binding: Binding) (view: StoryView) : string =
    let html =
        Element(
            "html",
            [ "lang", "en" ],
            [ Element(
                  "head",
                  [],
                  [ Element("meta", [ "charset", "utf-8" ], [])
                    Element("meta", [ "name", "viewport"; "content", "width=device-width, initial-scale=1" ], [])
                    plain "title" view.Header.Title
                    Element("style", [], [ Trusted stylesheet ]) ]
              )
              Element(
                  "body",
                  [],
                  [ toolbar binding.Download
                    Element(
                        "main",
                        [ "class", "bound-book" ],
                        [ titlePage binding.Pictures view
                          contents view
                          yield! view.Pages |> List.sortBy _.Number |> List.map (spread binding.Pictures view)
                          if not view.Party.IsEmpty then
                              company binding.Pictures view
                          colophon ]
                    )
                    Element("script", [], [ Trusted script ]) ]
              ) ]
        )

    "<!doctype html>\n" + render html

/// The book as the running server shows it: pictures from /story-files, and the folder export offered.
let served (folder: string) (view: StoryView) =
    let storyId = view.Header.Id

    document
        { Pictures = onDisk folder (servedSource storyId)
          Download = Some $"/api/stories/{Uri.EscapeDataString storyId}/book.zip" }
        view

/// The pictures the book shows that are on disk (plain paths only), each once.
let pictures (folder: string) (view: StoryView) =
    (view.Pages |> List.choose _.Image) @ (view.Party |> List.choose _.Portrait)
    |> List.filter (onDisk folder id >> Option.isSome)
    |> List.distinct

let private writeArchive (stream: Stream) (folder: string) (view: StoryView) =
    use archive = new ZipArchive(stream, ZipArchiveMode.Create, true)
    let root = view.Header.Id
    let book = archive.CreateEntry($"{root}/book.html", CompressionLevel.Optimal)

    do
        use writer = new StreamWriter(book.Open(), UTF8Encoding(false))

        writer.Write(
            document
                { Pictures = onDisk folder encoded
                  Download = None }
                view
        )

    // Pictures are already compressed.
    for relative in pictures folder view do
        archive.CreateEntryFromFile(onDiskPath folder relative, $"{root}/{relative}", CompressionLevel.NoCompression)
        |> ignore

/// The folder export: book.html with the pictures it shows, under one folder named for the story. Never the log
/// (pages.jsonl, story.json): only what the book prints. Built in memory, since Kestrel refuses synchronous writes.
let zip (folder: string) (view: StoryView) : byte array =
    use memory = new MemoryStream()
    writeArchive memory folder view
    memory.ToArray()
