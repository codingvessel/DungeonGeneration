using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class DungeonGenerator : Node2D
{
    private const int WIDTH = 60;
    private const int HEIGHT = 40;
    private const int MAX_ROOMS = 12;
    private const int MIN_ROOM_SIZE = 4;
    private const int MAX_ROOM_SIZE = 8;

    private Dictionary<Vector2I, TileType> grid = [];

    
    private List<Rect2I> rooms = [];
    private RandomNumberGenerator rng = new();
    private TileMapLayer wallLayer;

    public override void _Ready()
    {
        CreateNewDungeon();
    }

    private void CreateNewDungeon()
    {
        CleanupData();
        PopulateGridWithWall();
        CarveRooms();
        CarveCorridors();
        PlaceStaircase();
        DrawASCII();
        DrawTilemap();
    }

    // Clears the data-structures so we can start freshly.
    private void CleanupData()
    {
        grid.Clear();
        rooms.Clear();
        rng.Randomize();
        wallLayer = GetNode<TileMapLayer>("WallLayer");
    }

    // For quick testing of the generation
    public override void _Process(double delta)
    {
        if (Input.IsActionJustPressed("ui_accept"))
        {
            CreateNewDungeon();
        }
    }


    //Default Tile for every grid coordinate
    private void PopulateGridWithWall()
    {
        for (int x = 0; x < WIDTH; x++)
        {
            for (int y = 0; y < HEIGHT; y++)
            {
                grid[new Vector2I(x, y)] = TileType.WALL;
            }
        }
    }

    // Room placement pass:
    // We randomly generate rectangular rooms and try to place them on the map.
    // A room is only accepted if it does not overlap any previously placed room.
    // This creates a set of separated, walkable spaces that will later be
    // connected by corridors.
    private void CarveRooms()
    {

        for (int i = 0; i < MAX_ROOMS; i++)
        {
            int w = rng.RandiRange(MIN_ROOM_SIZE, MAX_ROOM_SIZE);
            int h = rng.RandiRange(MIN_ROOM_SIZE, MAX_ROOM_SIZE);
            int x = rng.RandiRange(1, WIDTH - w - 2);
            int y = rng.RandiRange(1, HEIGHT - h - 2);

            Rect2I newRoom = new Rect2I(x, y, w, h);
            if (NoOverlap(rooms, newRoom))
            {
                CarveRoom(newRoom);
                rooms.Add(newRoom);
            }
        }

    }

    // Converts the given room rectangle into walkable space.
    // Every tile inside the room's bounds is set to FLOOR,
    // effectively "digging out" the room from solid terrain.
    private void CarveRoom(Rect2I newRoom)
    {
        for (int x = newRoom.Position.X; x < newRoom.Position.X + newRoom.Size.X; x++)
        {
            for (int y = newRoom.Position.Y; y < newRoom.Position.Y + newRoom.Size.Y; y++)
            {
                SetTile(new Vector2I(x, y), TileType.FLOOR);
            }
        }
    }

    // Safely writes a tile into the dungeon grid.
    // The bounds check prevents accidental writes outside the map,
    // which simplifies room and corridor carving logic in higher-level code.
    // We don't need to handle edge-cases in the callers of this method. 
    private void SetTile(Vector2I pos, TileType tileType)
    {
        if (pos.X >= 0 && pos.X < WIDTH &&
            pos.Y >= 0 && pos.Y < HEIGHT)
        {
            grid[new Vector2I(pos.X, pos.Y)] = tileType;
        }
    }

    // Connects all generated rooms by carving corridors between their centers.
    // Each room is linked to the previous one, guaranteeing full connectivity.
    private void CarveCorridors()
    {
        for (int i = 1; i < rooms.Count; i++)
        {
            Vector2I centerA = rooms[i - 1].GetCenter();
            Vector2I centerB = rooms[i].GetCenter();
            CarveCorridor(centerA, centerB);
        }
    }


    // Digs a corridor between two room centers using a simple L-shape.
    // By randomly choosing the carving order, we introduce variation
    private void CarveCorridor(Vector2I centerA, Vector2I centerB)
    {
        if (rng.Randi() % 2 == 0)
        {
            CarveHorizontal(centerA.X, centerB.X, centerA.Y);
            CarveVertical(centerA.Y, centerB.Y, centerB.X);
        }
        else
        {
            CarveVertical(centerA.Y, centerB.Y, centerA.X);
            CarveHorizontal(centerA.X, centerB.X, centerB.Y);
        }
    }

    // Carves a horizontal corridor between two x-coordinates at a fixed y-position.
    // All tiles along the line are set to FLOOR.
    private void CarveHorizontal(int x1, int x2, int y)
    {
        int start = Math.Min(x1, x2);
        int end = Math.Max(x1, x2);

        for (int x = start; x <= end; x++)
        {
            SetTile(new Vector2I(x, y), TileType.FLOOR);
        }
    }

    // Carves a horizontal corridor between two y-coordinates at a fixed x-position.
    // All tiles along the line are set to FLOOR.
    private void CarveVertical(int y1, int y2, int x)
    {
        int start = Math.Min(y1, y2);
        int end = Math.Max(y1, y2);

        for (int y = start; y <= end; y++)
        {
            SetTile(new Vector2I(x, y), TileType.FLOOR);
        }
    }

    // Places a staircase in the center of a randomly selected room
    private void PlaceStaircase()
    {
        Rect2I stairsRoom = rooms[rng.RandiRange(0, rooms.Count - 1)];
        SetTile(stairsRoom.GetCenter(), TileType.STAIRCASE);
    }


    // Checks whether a new room can be placed without overlapping existing rooms.
    // Existing rooms are slightly expanded to enforce a one-tile buffer,
    // preventing rooms from touching each other directly.
    private static bool NoOverlap(List<Rect2I> rooms, Rect2I newRoom)
    {
        foreach (Rect2I room in rooms)
        {
            if (room.Grow(1).Intersects(newRoom))
            {
                return false;
            }

        }
        return true;
    }

    // Prints the logical dungeon grid as ASCII.
    // Each tile type is mapped to a simple character and
    // the full map is printed line by line to the console.
    private void DrawASCII()
    {
        Dictionary<TileType, string> symbols = new()

        {
            { TileType.WALL, "#" },
            { TileType.FLOOR, "." },
            { TileType.STAIRCASE, "<"}
        };

        for (int x = 0; x < WIDTH; x++)
        {
            string line = "";
            for (int y = 0; y < HEIGHT; y++)
            {
                line += symbols[grid[new Vector2I(x, y)]];
            }
            GD.Print(line);
        }
    }

    // Converts the logical dungeon grid into visible TileMap tiles.
    // Each TileType is mapped to a specific atlas coordinate.
    // The atlas coordinates are hardcoded and only chosen as an example,
    // therefore only works with the expected TileMap Spritesheet.
    private void DrawTilemap()
    {
        wallLayer.Clear();
        for (int x = 0; x < WIDTH; x++)
        {
            for (int y = 0; y < HEIGHT; y++)
            {
                Vector2I pos = new(x, y);

                switch (grid[pos])
                {
                    case TileType.WALL:
                        wallLayer.SetCell(pos, 0, new Vector2I(8, 1));
                        break;

                    case TileType.FLOOR:
                        wallLayer.SetCell(pos, 0, new Vector2I(5, 1));
                        break;

                    case TileType.STAIRCASE:
                        wallLayer.SetCell(pos, 0, new Vector2I(15, 4));
                        break;
                }
                wallLayer.GetCellTileData(pos);

            }
        }
    }

}
