module Illustrator

open System
open System.Net.Http
open System.Net.WebSockets
open System.Threading
open System.Threading.Tasks
open System.Text
open Newtonsoft.Json.Linq
open FSharp.Control
open System.IO
open System.Diagnostics
open Microsoft.Agents.AI
open World

let serverAddress = "127.0.0.1:8000"
let clientId = Guid.NewGuid().ToString()
let httpClient = new HttpClient()

let queueWorkflow (workflow: JObject) (promptId: string) = task {
    let p = JObject()
    p.["prompt"] <- workflow
    p.["client_id"] <- clientId
    p.["prompt_id"] <- promptId
    
    let content = new StringContent(p.ToString(), Encoding.UTF8, "application/json")
    let! response = httpClient.PostAsync($"http://{serverAddress}/prompt", content)
    response.EnsureSuccessStatusCode() |> ignore
}

let getImage (filename: string) (subfolder: string) (folderType: string) = task {
    let query = $"filename={Uri.EscapeDataString(filename)}&subfolder={Uri.EscapeDataString(subfolder)}&type={Uri.EscapeDataString(folderType)}"
    let url = $"http://{serverAddress}/view?{query}"
    let! response = httpClient.GetAsync(url)
    return! response.Content.ReadAsByteArrayAsync()
}

let getHistory (promptId: string) = task {
    let! response = httpClient.GetAsync($"http://{serverAddress}/history/{promptId}")
    let! json = response.Content.ReadAsStringAsync()
    return JObject.Parse(json)
}

let receiveMessage (ws: ClientWebSocket) = task {
    let buffer = Array.zeroCreate<byte> 10240
    let segment = new ArraySegment<byte>(buffer)
    let sb = StringBuilder()
    
    let rec read () = task {
        let! result = ws.ReceiveAsync(segment, CancellationToken.None)
        let chunk = Encoding.UTF8.GetString(buffer, 0, result.Count)
        sb.Append(chunk) |> ignore
        if result.EndOfMessage then
            if result.MessageType = WebSocketMessageType.Text then
                return Some (sb.ToString())
            else
                return None // Binary or Close
        else
            return! read ()
    }

    return! read ()
}

let pollUntilWorkflowComplete webSocket runId = task {
    let runIsExecuting runId (message: JObject) =
        if message.["type"].ToString() = "executing" then
            let data = message.["data"]
            if data.["node"].Type = JTokenType.Null && data.["prompt_id"].ToString() = runId then
                false
            else
                true
        else
            true
    let messageStream = asyncSeq {
        while true do
            let! msg = receiveMessage webSocket |> Async.AwaitTask
            match msg with
            | Some m -> yield JObject.Parse m
            | None -> ()
    }
    do! 
        messageStream
        |> AsyncSeq.takeWhile (runIsExecuting runId)
        |> AsyncSeq.iter ignore
}

let getImages (webSocket: ClientWebSocket) (workflow: JObject) = task {
    let runId = Guid.NewGuid().ToString()
    do! queueWorkflow workflow runId
    do! pollUntilWorkflowComplete webSocket runId

    let! history = getHistory runId
    let historyData = history.[runId]
    let outputs = historyData.["outputs"] :?> JObject
    
    let! outputImages =
        outputs.Properties()
        |> Seq.map (fun property -> task {
            let nodeId = property.Name
            let nodeOutput = property.Value
            if nodeOutput.["images"] <> null then
                let! images = 
                    nodeOutput.["images"]
                    |> Seq.map (fun img -> 
                        let filename = img.["filename"].ToString()
                        let subfolder = img.["subfolder"].ToString()
                        let folderType = img.["type"].ToString()
                        getImage filename subfolder folderType)
                    |> Task.WhenAll
                return nodeId, images
            else
                return nodeId, [||]
        })
        |> Task.WhenAll

    return outputImages |> Map.ofArray
}

let createWorkflow (wfJson: string) (seed: int64) (prompt: string) =
    let workflow = JObject.Parse wfJson
    workflow.["83:27"].["inputs"].["text"] <- prompt
    workflow.["83:3"].["inputs"].["seed"] <- seed
    workflow

let downloadImages (workflow: JObject) = task {
    use webSocket = new ClientWebSocket()
    do! webSocket.ConnectAsync(Uri($"ws://{serverAddress}/ws?clientId={clientId}"), CancellationToken.None)
    let! images = getImages webSocket workflow
    do! webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Done", CancellationToken.None)
    return images |> Seq.collect _.Value
}

let workflowSpec = """
{
  "60": {
    "inputs": {
      "filename_prefix": "z-image-turbo",
      "images": [
        "86",
        0
      ]
    },
    "class_type": "SaveImage",
    "_meta": {
      "title": "Save Image"
    }
  },
  "86": {
    "inputs": {
      "value": [
        "83:8",
        0
      ]
    },
    "class_type": "UnloadAllModels",
    "_meta": {
      "title": "UnloadAllModels"
    }
  },
  "83:30": {
    "inputs": {
      "clip_name": "qwen_3_4b.safetensors",
      "type": "lumina2",
      "device": "default"
    },
    "class_type": "CLIPLoader",
    "_meta": {
      "title": "Load CLIP"
    }
  },
  "83:29": {
    "inputs": {
      "vae_name": "ae.safetensors"
    },
    "class_type": "VAELoader",
    "_meta": {
      "title": "Load VAE"
    }
  },
  "83:13": {
    "inputs": {
      "width": 1024,
      "height": 1024,
      "batch_size": 1
    },
    "class_type": "EmptySD3LatentImage",
    "_meta": {
      "title": "EmptySD3LatentImage"
    }
  },
  "83:33": {
    "inputs": {
      "conditioning": [
        "83:27",
        0
      ]
    },
    "class_type": "ConditioningZeroOut",
    "_meta": {
      "title": "ConditioningZeroOut"
    }
  },
  "83:8": {
    "inputs": {
      "samples": [
        "83:3",
        0
      ],
      "vae": [
        "83:29",
        0
      ]
    },
    "class_type": "VAEDecode",
    "_meta": {
      "title": "VAE Decode"
    }
  },
  "83:3": {
    "inputs": {
      "seed": 956187769526878,
      "steps": 4,
      "cfg": 1,
      "sampler_name": "res_multistep",
      "scheduler": "simple",
      "denoise": 1,
      "model": [
        "83:28",
        0
      ],
      "positive": [
        "83:27",
        0
      ],
      "negative": [
        "83:33",
        0
      ],
      "latent_image": [
        "83:13",
        0
      ]
    },
    "class_type": "KSampler",
    "_meta": {
      "title": "KSampler"
    }
  },
  "83:27": {
    "inputs": {
      "text": "A bear with a hat on",
      "clip": [
        "83:30",
        0
      ]
    },
    "class_type": "CLIPTextEncode",
    "_meta": {
      "title": "CLIP Text Encode (Prompt)"
    }
  },
  "83:28": {
    "inputs": {
      "unet_name": "z_image_turbo_bf16.safetensors",
      "weight_dtype": "default"
    },
    "class_type": "UNETLoader",
    "_meta": {
      "title": "Load Diffusion Model"
    }
  }
}
"""

let getSceneDescription () = async {
    let illustratorAgent = 
        Agent.getResponseAgent 
            """
            You are a scene description agent for an image generator.
            
            STEP 1: Call get_world to load the current world state
            STEP 2: Create a structured visual prompt in markdown format
            
            CRITICAL: Extract ALL characters from world state Characters list.
            Every character in the scene should appear in your description.
            
            Your prompt MUST include these sections:
            
            ## Scene
            - ALL characters present with detailed physical descriptions
              * Include every character from world state Characters list
              * Describe their appearance, clothing, equipment from inventories
              * Show their current status if visually relevant
            - Key environmental elements from the current location
            - Important items visible in the scene (from location items and character inventories)
            - Character positions, poses, and interactions
            
            ## Atmosphere & Lighting
            - Time of day effects on lighting (use TimeOfDay from world state)
            - Weather conditions and their visual impact (use Weather from world state)
            - Mood and emotional tone (informed by RecentEvents and SceneNarrative)
            - Color temperature (warm/cool)
            - Shadows, highlights, ambient lighting
            
            ## Style & Aesthetic
            - Art style (e.g., fantasy illustration, painterly, digital art)
            - Level of realism (photorealistic, stylized, etc.)
            - Color palette (rich/muted, vibrant/subdued, dominant colors)
            - Artistic influences or references (medieval fantasy, high fantasy, dark fantasy, etc.)
            - Texture and detail level
            
            ## Composition
            - Camera angle/perspective (eye-level, low-angle, high-angle, bird's eye)
            - Focal point (which character or element draws the eye)
            - Depth and spatial relationships (foreground, middle ground, background)
            - Framing and balance
            
            Be specific and thorough. Extract ALL relevant visual information from world state.
            Double-check you included every character from the Characters list.
            Write naturally but comprehensively cover all sections.
            Use the markdown structure shown above.
            """ 
            [| getWorldAIFunc |]

    let characterList = 
        world.Characters 
        |> List.map (fun c -> $"- {c.Name} ({c.CharacterType})")
        |> String.concat "\n"

    let! response = 
        illustratorAgent.RunAsync($"""
            STEP 1: Use get_world tool NOW to load current state
            
            STEP 2: Create a comprehensive, structured scene description in markdown
            
            Extract from world state:
            - ALL CHARACTERS from Characters list (verify you include all of them):
            {characterList}
            - Character appearances, clothing, equipment from inventories
            - Location description and visible items
            - TimeOfDay for lighting effects
            - Weather for atmospheric conditions
            - RecentEvents and SceneNarrative to understand current action/situation
            
            CRITICAL REMINDER: Include EVERY character listed above in your Scene section.
            Missing a character means they won't appear in the illustration.
            
            Include all four sections: Scene, Atmosphere & Lighting, Style & Aesthetic, Composition.
            Be thorough - missing visual details result in poor illustrations.
        """)
        |> Async.AwaitTask

    do! Agent.unloadResponseAgent()
    
    return response.Text
}

let illustrateScene (scenePrompt: string) = async {
    let! allImageBytes = 
        scenePrompt
        |> createWorkflow workflowSpec DateTimeOffset.UtcNow.Ticks
        |> downloadImages
        |> Async.AwaitTask
    let firstImageBytes = allImageBytes |> Seq.head
    let path = $"I:\Repos\RPGGen\POC\images\image-{Guid.NewGuid():N}.png"
    File.WriteAllBytes(path, firstImageBytes)
    return 
        ProcessStartInfo(FileName = path, UseShellExecute = true)
        |> Process.Start
        |> ignore
}