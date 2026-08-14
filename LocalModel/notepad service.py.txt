from fastapi import FastAPI, HTTPException
from pydantic import BaseModel
import requests
import json

app = FastAPI()
OLLAMA_URL = "http://localhost:11434/api/generate"
MODEL_NAME = "qwen2.5-coder:7b"

class PromptRequest(BaseModel):
    prompt: str
    system: str = ""
    temperature: float = 0.7

class PromptResponse(BaseModel):
    response: str
    model: str

@app.post("/generate")
async def generate(req: PromptRequest):
    try:
        payload = {
            "model": MODEL_NAME,
            "prompt": req.prompt,
            "system": req.system,
            "stream": False,
            "options": {"temperature": req.temperature}
        }
        response = requests.post(OLLAMA_URL, json=payload, timeout=60)
        response.raise_for_status()
        result = response.json()
        return PromptResponse(response=result["response"], model=MODEL_NAME)
    except Exception as e:
        raise HTTPException(status_code=500, detail=str(e))

@app.post("/interpret-prompt")
async def interpret_prompt(req: PromptRequest):
    system_prompt = """You are a track designer for RaceQuest. Convert the user's description into JSON parameters for the Blender track generator.
Output ONLY valid JSON with these fields:
- trackType: "straight" | "hill_up" | "turn_90_right"
- length: float (meters, default 40.0)
- elevation_change: float (meters, default 0.0)
- radius: float (meters, default 28.0 for turns)
- segments: int (mesh detail, default 8)

Example: "Build a 40m straight with 2m uphill" -> {"trackType":"hill_up","length":40.0,"elevation_change":2.0,"segments":8}
"""
    try:
        payload = {
            "model": MODEL_NAME,
            "prompt": req.prompt,
            "system": system_prompt,
            "stream": False,
            "format": "json",
            "options": {"temperature": 0.3}
        }
        response = requests.post(OLLAMA_URL, json=payload, timeout=60)
        response.raise_for_status()
        result = response.json()
        try:
            params = json.loads(result["response"])
            return {"status": "SUCCESS", "parameters": params}
        except json.JSONDecodeError:
            return {"status": "ERROR", "error": "Model did not return valid JSON", "raw": result["response"]}
    except Exception as e:
        raise HTTPException(status_code=500, detail=str(e))

@app.post("/validate-design")
async def validate_design(req: PromptRequest):
    system_prompt = """You are a design law enforcer for RaceQuest. Check if the proposed design violates any rules:
- No pay-to-win mechanics
- All colors from locked palette (Ignition Orange #FF5E3A, Asphalt Indigo #211E2B, Signal Cyan #35E0FF, etc.)
- Meaning-hues only on meaning objects
- Budget limits: car body <=15k tris, textures <=2048^2
- No RNG affecting outcomes

Respond with JSON: {"compliant": true/false, "violations": []}
"""
    try:
        payload = {
            "model": MODEL_NAME,
            "prompt": req.prompt,
            "system": system_prompt,
            "stream": False,
            "format": "json",
            "options": {"temperature": 0.2}
        }
        response = requests.post(OLLAMA_URL, json=payload, timeout=60)
        response.raise_for_status()
        result = response.json()
        try:
            validation = json.loads(result["response"])
            return {"status": "SUCCESS", "validation": validation}
        except json.JSONDecodeError:
            return {"status": "ERROR", "error": "Model did not return valid JSON", "raw": result["response"]}
    except Exception as e:
        raise HTTPException(status_code=500, detail=str(e))

if __name__ == "__main__":
    import uvicorn
    uvicorn.run(app, host="0.0.0.0", port=8000)