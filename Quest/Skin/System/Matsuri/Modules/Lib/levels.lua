local ui = require("harbor")
local menu = {}
local courses = {"All", "Easy", "Normal", "Hard", "Extreme", "Extra"}
local orders = {"Library", "Low first", "High first"}
local index, query, course, rating, order
local rows, line, column, available, page
local perPage = 9

local function layout()
    rows = {}
    local function add(y,items,spacing)
        local row = {}
        for i,item in ipairs(items) do
            item.x, item.y, item.w = 640+(i-(#items+1)/2)*spacing, y, spacing-10
            row[i] = item
        end
        rows[#rows+1] = row
    end
    local choices = {}
    for i,name in ipairs(courses) do choices[i] = {name,"course",i-2,course==i-2} end
    add(128,choices,186)
    local nums = {{"All","level",-1,rating<0}}
    local pages = math.ceil(available.Count/perPage)
    if pages>1 then nums[#nums+1] = {"<","page",-1} end
    for i=page*perPage,math.min(available.Count,(page+1)*perPage)-1 do
        local n = available[i]
        nums[#nums+1] = {tostring(n),"level",n,n==rating}
    end
    if pages>1 then nums[#nums+1] = {">","page",1} end
    if #nums<=6 then add(310,nums,186)
    else
        local split = math.ceil(#nums/2)
        add(268,{table.unpack(nums,1,split)},186)
        add(350,{table.unpack(nums,split+1)},186)
    end
    local sorts = {}
    for i,value in ipairs({0,1,-1}) do sorts[i] = {orders[i],"sort",value,order==value} end
    add(488,sorts,372)
    local actions = {{"Back","back"},{"Reset","reset"}}
    if rating>=0 then actions[#actions+1] = {"Jump to "..rating,"jump"} end
    actions[#actions+1] = {"Apply","apply"}
    add(625,actions,1116/#actions)
    column = math.min(column,#rows[line])
end

local function refresh()
    available = index:Levels(query,course)
    page = 0
    for i=0,available.Count-1 do
        if available[i]==rating then page = math.floor(i/perPage); break end
    end
    layout()
end

function menu.open(search,text,current)
    index, query = search,text
    course,rating,order = current.course,current.rating,current.order
    line,column,rows = 1,course+2,nil
    refresh()
end

function menu.close()
    index,available,rows = nil,nil,nil
end

function menu.update(x,y)
    if ui.cancel() then return "back" end
    if x then
        local found
        for i,row in ipairs(rows) do
            for j,item in ipairs(row) do
                if math.abs(x-item.x)<=item.w/2 and math.abs(y-item.y)<=38 then
                    line,column,found=i,j,true
                end
            end
        end
        if not found then return end
    else
        local dx,dy = ui.axis(true),ui.axis(false)
        if dy~=0 then
            local old = rows[line][column].x
            line = ui.move(line,dy,#rows)
            local distance = math.huge
            for j,item in ipairs(rows[line]) do
                if math.abs(old-item.x)<distance then column,distance=j,math.abs(old-item.x) end
            end
        elseif dx~=0 then column = ui.move(column,dx,#rows[line]) end
        if not ui.confirm() then return end
    end
    local item = rows[line][column]
    local action,value = item[2],item[3]
    if action=="back" then return "back" end
    if action=="apply" or action=="jump" then
        local jump = action=="jump" and rating or nil
        if jump and order==0 then order=1 end
        return "apply",{course=course,rating=jump and -1 or rating,order=order},jump
    end
    ui.sound("Move")
    if action=="reset" then
        course,rating,order,line,column = -1,-1,0,1,1
        refresh()
    elseif action=="course" then
        if course~=value then course,rating=value,-1; refresh() end
    else
        if action=="sort" then order=value
        elseif action=="level" then rating=value
        elseif action=="page" then
            page=(page+value)%math.ceil(available.Count/perPage)
            line,column=2,1
        end
        layout()
    end
end

function menu.draw()
    ui.sprite("Panel",640,360,1176,692)
    ui.text("Difficulty",640,62,29,ui.blue)
    local pages = math.ceil(available.Count/perPage)
    ui.text("Level"..(pages>1 and "    "..(page+1).." / "..pages or ""),640,210,26,ui.blue)
    ui.text("Sort by level",640,427,26,ui.blue)
    for i,row in ipairs(rows) do
        for j,item in ipairs(row) do
            local active = i==line and j==column
            ui.sprite(active and "Focus" or "Row",item.x,item.y,item.w,79)
            if item[4] then
                ui.image("Light"):SetColor(ui.gold)
                ui.sprite("Light",item.x,item.y+32,item.w-20,6)
            end
            ui.text(item[1],item.x,item.y+8,26,item[2]=="apply" and not active and ui.gold or ui.white,item.w+14)
        end
    end
end

return menu
