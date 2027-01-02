/// The painter's brief (#662): just before a page is painted the model reads it and says where each person in the picture
/// stands, what they do and what they hold. Any failure leaves the storyteller's own line (`Shot`) to the painter.
module RPGGen.Engine.SceneStep

open System
open System.Net.Http
open System.Threading
open RPGGen.Core

type Figure =
    { Name: string
      Stands: string
      Does: string }

type Scene =
    { Figures: Figure list; Around: string }

/// The picture waits for its brief no longer than this.
let private longest = TimeSpan.FromSeconds 15.0

let private sentence (text: string) = text.Trim().TrimEnd('.') + "."

let private first (change: char -> char) (text: string) = if text = "" then "" else string (change text[0]) + text[1..]

/// The scene as the painter reads it. None when it is not of these people, each once, in whatever order.
let words (people: string list) (scene: Scene) =
    let blank (figure: Figure) = String.IsNullOrWhiteSpace figure.Stands || String.IsNullOrWhiteSpace figure.Does

    if
        (scene.Figures |> List.map _.Name.Trim() |> List.sort) <> List.sort people
        || scene.Figures |> List.exists blank
    then
        None
    else
        let figures =
            scene.Figures
            |> List.map (fun figure ->
                let place = figure.Stands.Trim().TrimEnd('.') |> first Char.ToUpperInvariant
                $"{place}, {figure.Name.Trim()} {figure.Does |> sentence |> first Char.ToLowerInvariant}")

        let count =
            match people with
            | [ _ ] -> "A scene with one figure."
            | _ -> $"A scene with {people.Length} separate figures."

        let around = if String.IsNullOrWhiteSpace scene.Around then [] else [ sentence scene.Around ]
        Some(String.concat " " ([ count ] @ figures @ around))

/// A hero's name for the request, with the weapons that are theirs: whose staff it is that glows.
let private person (world: World) (character: Character) =
    let weapons =
        World.itemsHeldBy character.Id world
        |> List.filter (fun item -> item.Kind.IsWeapon && not (item.Tags.Contains "destroyed"))
        |> List.map _.Name

    if List.contains character.Id world.Party && not weapons.IsEmpty then
        $"""{character.Name} (owns: {String.concat ", " weapons})"""
    else
        character.Name

/// The brief asked of the model at `settings`.
let describer (http: HttpClient) (settings: Llm.Settings) : Illustrate.Describe =
    let agent =
        { Llm.agent (Llm.chatClient http settings) "scene" ScenePrompts.describer 0.3f with
            MaxTokens = 800
            AsksAgain = false }

    fun page world shot cast ct ->
        task {
            match cast |> List.map _.Name with
            | [] -> return None
            | people ->
                use limit = CancellationTokenSource.CreateLinkedTokenSource ct
                limit.CancelAfter longest

                try
                    use _span = Telemetry.span "scene"
                    let schema = Schema.forType<Scene> Schema.Ids.Empty |> Schema.exactTopList "Figures" people.Length

                    let request =
                        ScenePrompts.request page.Input page.Narration shot.Shot (cast |> List.map (person world))

                    let! scene = (Llm.jsonAnswer<Scene> agent "scene" schema request limit.Token).WaitAsync limit.Token

                    return scene |> Result.toOption |> Option.bind (words people)
                with _ when not ct.IsCancellationRequested ->
                    return None
        }
