-- Each OpenTaiko module has its own Lua state. Let the host dispose its handles.
local ui = {}
local sprites, fonts, sounds = {}, {}, {}
local base = "../../../"

function ui.load(path)
    base = path or base
    local color = function(hex) return COLOR:CreateColorFromHex("ff" .. hex) end
    ui.ink, ui.gold = color("092839"), color("ffc660")
    ui.white, ui.blue, ui.coral = color("fffaf0"), color("81ede8"), color("ff7659")
    ui.clear = COLOR:CreateColorFromRGBA(0, 0, 0, 0)
end

function ui.image(key)
    if not sprites[key] then
        sprites[key] = TEXTURE:CreateTextureSync(base .. "Graphics/" .. key .. ".png")
    end
    return sprites[key]
end

function ui.sprite(key, x, y, width, height)
    local texture = ui.image(key)
    texture:SetScale(width / texture.Width, height and height / texture.Height or width / texture.Width)
    texture:DrawAtAnchor(x, y, "center")
end

function ui.text(value, x, y, size, color, width, anchor)
    if not fonts[size] then fonts[size] = TEXT:CreateGlyphCached(size) end
    fonts[size]:Draw(tostring(value), x, y, color or ui.white, ui.clear, 1, 1, width or 0, anchor or "center")
end

function ui.sound(name)
    if not sounds[name] then sounds[name] = SOUND:CreateSFX(base .. "Sounds/" .. name .. ".ogg") end
    sounds[name]:Play()
end

function ui.backdrop()
    ui.image("1_Title/Background"):Draw(0, 0)
end

function ui.row(x, y, w, name, active, value)
    ui.sprite(active and "Focus" or "Row", x, y, w, 74)
    local color = ui.white
    ui.text(name, x-w/2+26, y+7, 27, color, w-(value and 236 or 95), "left")
    if value then ui.text(value, x+w/2-48, y+7, 24, active and ui.white or ui.blue, 172, "right") end
end

function ui.confirm()
    return INPUT:KeyboardPressed("Return") or INPUT:Pressed("Decide")
end

function ui.cancel()
    return INPUT:KeyboardPressed("Escape") or INPUT:Pressed("Cancel")
end

function ui.axis(horizontal)
    if INPUT:KeyboardPressed(horizontal and "LeftArrow" or "UpArrow") then return -1 end
    if INPUT:KeyboardPressed(horizontal and "RightArrow" or "DownArrow") then return 1 end
    if not horizontal then
        if INPUT:Pressed("LBlue") then return -1 end
        if INPUT:Pressed("RBlue") then return 1 end
    end
    return 0
end

function ui.move(i, delta, count)
    if delta ~= 0 and count > 1 then
        ui.sound("Move")
        return (i-1+delta) % count + 1
    end
    return i
end

function ui.curtain(t)
    local w = 676*t*t*(3-2*t)
    for _,side in ipairs({-1,1}) do
        local x = 640 + side*(640-w)
        for _,band in ipairs({{0,10,ui.coral},{10,23,ui.blue},{33,680,ui.ink}}) do
            ui.image("Light"):SetColor(band[3])
            ui.sprite("Light",x+side*(band[1]+band[2]/2),360,band[2],720)
        end
    end
end

return ui
