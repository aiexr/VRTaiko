local ui = require("harbor")
local keyboard = {}
local letters = {"1234567890","QWERTYUIOP","ASDFGHJKL","ZXCVBNM"}
local marks = {"!@#$%^&*()","-_=+[]{}|~",":;\"'?,./\\","<>`!@#&"}
local keys, line, column, text, results, selection, index
local chartLabel
local function layout(symbols)
    keys = {
        {{"Clear", 916, 158}, {"Done", 1100, 180}},
        {{"<", 146, 110}, {"Result", 640, 850}, {">", 1134, 110}},
    }
    for _, chars in ipairs(symbols and marks or letters) do
        local row = {}
        for i=1,#chars do
            row[i] = {chars:sub(i,i),640+(i-(#chars+1)/2)*110,99}
        end
        keys[#keys+1] = row
    end
    keys[7] = {{symbols and "ABC" or "#+=",225,260},{"Space",640,540},{"Delete",1055,260}}
end

local function filter()
    results = index.Ready and index:Find(text) or nil
    selection = 0
end

function keyboard.open(search, query, cursor, sortedLabel)
    chartLabel = sortedLabel
    layout(false)
    index, text, line, column = search, query, 4, 1
    filter()
    if results and cursor < results.Count then selection = cursor end
end

function keyboard.close()
    index, results, chartLabel = nil, nil, nil
end

-- Clicks and thumbstick navigation share the same key geometry.
local function center(row) return 82 + (row-1)*92 end
local function move(dx,dy)
    if dy ~= 0 then
        local x = keys[line][column][2]
        line = ui.move(line,dy,#keys)
        local distance = math.huge
        for i,key in ipairs(keys[line]) do
            local d = math.abs(x-key[2])
            if d < distance then column,distance = i,d end
        end
    elseif dx ~= 0 then column = ui.move(column,dx,#keys[line]) end
end

function keyboard.update(x,y)
    if not results and index.Ready then filter() end
    if ui.cancel() then return "cancel" end
    if x then
        local hit = math.floor((y-82)/92+.5)+1
        if not keys[hit] or math.abs(y-center(hit))>40 then return end
        local found
        for i,key in ipairs(keys[hit]) do
            if math.abs(x-key[2]) <= key[3]/2 then found=i; break end
        end
        if not found then return end
        line,column = hit,found
    else
        move(ui.axis(true),ui.axis(false))
        if not ui.confirm() then return end
    end
    local key = keys[line][column][1]
    local count = results and results.Count or 0
    if key=="Done" or key=="Result" then
        if not text:find("%S") then return "clear" end
        if count > 0 then return "apply",text,results,selection end
        return
    end
    ui.sound("Move")
    if key=="<" or key==">" then
        if count>0 then selection=(selection+(key=="<" and -1 or 1))%count end
    elseif key=="#+=" or key=="ABC" then layout(key=="#+=")
    else
        if key=="Clear" then text=""
        elseif key=="Delete" then text=text:sub(1,-2)
        elseif #text<48 then text=text..(key=="Space" and " " or key)
        else return end
        filter()
    end
end

function keyboard.draw()
    ui.sprite("Panel",640,360,1176,692)
    ui.sprite("Row",456,82,726,80)
    ui.text(text=="" and "Search title, artist or difficulty" or text,118,95,29,
        text=="" and ui.blue or ui.white,676,"left")
    local count = results and results.Count or 0
    for r,keysInRow in ipairs(keys) do
        for c,key in ipairs(keysInRow) do
            local label,x,w = key[1],key[2],key[3]
            local y = center(r)
            local active = r==line and c==column
            if active then
                ui.image("Light"):SetColor(ui.gold)
                ui.sprite("Light",x,y,w,70)
            else
                ui.sprite("Row",x,y,w,80)
            end
            local ink = active and ui.ink or ui.white
            if label=="Result" then
                if count==0 then
                    ui.text(results and "No matching songs" or "Searching…",x,y+12,28,ink)
                else
                    local song = results[selection]
                    local sub = chartLabel and chartLabel(selection) or song.Subtitle or ""
                    ui.text(song.SongTitle,242,y+(sub=="" and 11 or -3),25,ink,610,"left")
                    if sub~="" then ui.text(sub,242,y+29,18,active and ui.ink or ui.blue,610,"left") end
                    ui.text((selection+1).." / "..count,948,y+10,23,active and ui.ink or ui.gold,178)
                end
            else
                ui.text(label,x,y+12,#label==1 and 30 or 26,active and ui.ink or label=="Done" and ui.gold or ui.white,w-12)
            end
        end
    end
end
return keyboard
