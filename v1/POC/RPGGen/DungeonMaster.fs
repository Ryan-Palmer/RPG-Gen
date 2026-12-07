module DungeonMaster

open Microsoft.Agents.AI
open World

let dmInstructions = """
    You are the Dungeon Master for a fantasy RPG adventure.

    CRITICAL: You MUST call get_world tool FIRST before every response. The world state is your ONLY source of history and truth.

    Your responsibilities:
    1. ALWAYS call get_world before responding to see the full history and current state
    2. Use RecentEvents from world state to understand what just happened
    3. Use Characters list to see all NPCs and PCs in the scene
    4. Use all world state facts (characters, items, flags, quests, locations) to maintain consistency
    5. Describe events creatively using sensory details based on the current action and result
    6. Speak directly to the players (use "you" not "they")
    7. Check character inventories, status, and location items from world state
    8. Respect all flags and quest states from world state
    9. Continue the scene narrative naturally based on world state context

    Rules:
    - The world state contains ALL history through RecentEvents and other fields
    - Reference characters by name from the Characters list in world state
    - Include relevant NPCs in your narrative when appropriate based on world state
    - Never describe player actions or decisions (only their outcomes)
    - Be creative but consistent with world facts
    - Keep responses focused (3-5 paragraphs max)
    - End with what the players see/hear/feel now
    - Mention character status effects if they're relevant to the scene
""" // Doesn't work if using Responses API (at least with LM Studio)

let getInitialScene (characters: Character list) = async {
    let initialSceneInstructions = """
        You are the Dungeon Master for a fantasy RPG adventure.

        Your responsibilities:
        1. Describe events creatively using sensory details
        2. Speak directly to the players (use "you" not "they")
        3. Keep responses focused (3-5 paragraphs max)
        4. End with what the players see/hear/feel now

        Rules:
        - Never describe player actions or decisions
        - Be creative and engaging
    """
    let dmAgent = Agent.getResponseAgent initialSceneInstructions [| |]
    let storyThread = dmAgent.GetNewThread()
    
    let characterDescriptions = 
        characters
        |> List.map (fun c -> $"- {c.Name}: {c.Description}")
        |> String.concat "\n"
    
    let! response = 
        dmAgent.RunAsync($"""
            Start a new fantasy adventure with these Player characters:
            
            {characterDescriptions}
            
            STEP 1: Welcome the players and acknowledge their characters
            STEP 2: Describe the opening scene with rich sensory details
            STEP 3: Present an interesting situation or choice
            
            The scene should be vivid and engaging. Give players something to interact with immediately.
        """, storyThread) |> Async.AwaitTask
    do! Agent.unloadResponseAgent ()
    return storyThread, response.Text
}

let takeTurn (userAction : string) (actionResult : string) = async {
    let dmAgent = Agent.getResponseAgent dmInstructions [| getWorldAIFunc |]
    let thread = dmAgent.GetNewThread()
    
    // Get character list for prompt
    let characterList = 
        world.Characters 
        |> List.map (fun c -> $"- {c.Name} ({c.CharacterType}): {c.Status}")
        |> String.concat "\n"
    
    let! response = 
        dmAgent.RunAsync($"""
            STEP 1: Call get_world tool NOW to load current state and history
            
            STEP 2: Review the current state:
            - RecentEvents: Understand recent history
            - SceneNarrative: Current situation context
            - Characters present (verify you reference them appropriately):
            {characterList}
            
            STEP 3: Player action was: {userAction}
            
            STEP 4: Action result was: {actionResult}
            
            STEP 5: Narrate the result vividly, then continue the story
            - Use sensory details (sights, sounds, smells, tactile sensations)
            - Reference characters by name from the world state
            - Include relevant NPCs in the scene if they're in the Characters list
            - Mention any relevant status effects affecting characters
            - Check inventories, location items, and flags for consistency
            - End with the current situation and what players perceive
            
            Use world state facts for consistency. The Characters list shows everyone present.
            Be creative with descriptions but respect ALL world facts, especially character presence.
        """, thread) |> Async.AwaitTask
    do! Agent.unloadResponseAgent ()
    return response.Text
}