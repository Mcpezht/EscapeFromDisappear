using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace EscapeFromDisappear;

public class Game1 : Game
{
    private GraphicsDeviceManager _graphics;
    private SpriteBatch _spriteBatch;

    // 游戏状态
    enum GameState { Start, Playing, GameOver, Victory }
    private GameState _state = GameState.Start;

    // 迷宫数据
    private const int COLS = 20;
    private const int ROWS = 15;
    private const int CELL_SIZE = 36;
    private Cell[,] _maze;

    // 玩家和NPC
    private Rectangle _player;
    private Rectangle _npc;
    private float _playerSpeed = 180f;
    private float _npcSpeed = 110f;

    // 金币
    private List<Coin> _coins = new List<Coin>();
    private int _score = 0;
    private const int TOTAL_COINS = 15;

    // 输入
    private KeyboardState _prevKeyboard;
    private Vector2 _moveDirection;

    // NPC 寻路
    private List<Vector2> _npcPath = new List<Vector2>();
    private int _pathIndex = 0;
    private float _npcPathTimer = 0f;
    private const float NPC_PATH_UPDATE_INTERVAL = 0.5f;

    // 视觉
    private Texture2D _playerTexture;
    private Texture2D _npcTexture;
    private Texture2D _coinTexture;

    // 迷宫单元格
    public class Cell
    {
        public bool Top = true, Bottom = true, Left = true, Right = true;
        public bool Visited = false;
        public bool AllWalls() => Top && Bottom && Left && Right;
    }

    // 金币类
    public class Coin
    {
        public int X, Y;
        public Rectangle Rect;
        public bool Collected;
    }

    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    protected override void Initialize()
    {
        _graphics.PreferredBackBufferWidth = COLS * CELL_SIZE;
        _graphics.PreferredBackBufferHeight = ROWS * CELL_SIZE;
        _graphics.ApplyChanges();

        base.Initialize();
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _playerTexture = Content.Load<Texture2D>("player");
        _npcTexture = Content.Load<Texture2D>("hsh");
        _coinTexture = Content.Load<Texture2D>("coin");
    }

    // 生成迷宫（递归回溯算法）
    private void GenerateMaze()
    {
        _maze = new Cell[COLS, ROWS];
        for (int x = 0; x < COLS; x++)
            for (int y = 0; y < ROWS; y++)
                _maze[x, y] = new Cell();

        Random rand = new Random();
        Stack<Point> stack = new Stack<Point>();
        int startX = rand.Next(COLS);
        int startY = rand.Next(ROWS);
        _maze[startX, startY].Visited = true;
        stack.Push(new Point(startX, startY));

        int[][] dirs = new int[][] { new[] { 0, -1 }, new[] { 1, 0 }, new[] { 0, 1 }, new[] { -1, 0 } };

        while (stack.Count > 0)
        {
            Point current = stack.Peek();
            List<int> unvisited = new List<int>();

            for (int i = 0; i < 4; i++)
            {
                int nx = current.X + dirs[i][0];
                int ny = current.Y + dirs[i][1];
                if (nx >= 0 && nx < COLS && ny >= 0 && ny < ROWS && !_maze[nx, ny].Visited)
                    unvisited.Add(i);
            }

            if (unvisited.Count > 0)
            {
                int dir = unvisited[rand.Next(unvisited.Count)];
                int nx = current.X + dirs[dir][0];
                int ny = current.Y + dirs[dir][1];

                if (dir == 0) { _maze[current.X, current.Y].Top = false; _maze[nx, ny].Bottom = false; }
                else if (dir == 1) { _maze[current.X, current.Y].Right = false; _maze[nx, ny].Left = false; }
                else if (dir == 2) { _maze[current.X, current.Y].Bottom = false; _maze[nx, ny].Top = false; }
                else if (dir == 3) { _maze[current.X, current.Y].Left = false; _maze[nx, ny].Right = false; }

                _maze[nx, ny].Visited = true;
                stack.Push(new Point(nx, ny));
            }
            else
            {
                stack.Pop();
            }
        }
    }

    // 碰撞检测
    private bool CanMoveTo(Rectangle rect)
    {
        int left = rect.Left / CELL_SIZE;
        int right = (rect.Right - 1) / CELL_SIZE;
        int top = rect.Top / CELL_SIZE;
        int bottom = (rect.Bottom - 1) / CELL_SIZE;

        for (int x = left; x <= right; x++)
        {
            for (int y = top; y <= bottom; y++)
            {
                if (x < 0 || x >= COLS || y < 0 || y >= ROWS) return false;
                Cell cell = _maze[x, y];

                if (cell.Top && rect.Top <= y * CELL_SIZE) return false;
                if (cell.Bottom && rect.Bottom >= (y + 1) * CELL_SIZE) return false;
                if (cell.Left && rect.Left <= x * CELL_SIZE) return false;
                if (cell.Right && rect.Right >= (x + 1) * CELL_SIZE) return false;
            }
        }
        return true;
    }

    // BFS 寻路（修复版）
    private List<Vector2> FindPath(Vector2 start, Vector2 target)
    {
        int startX = (int)start.X / CELL_SIZE;
        int startY = (int)start.Y / CELL_SIZE;
        int targetX = (int)target.X / CELL_SIZE;
        int targetY = (int)target.Y / CELL_SIZE;

        // 如果起点和终点在同一个格子，返回空路径
        if (startX == targetX && startY == targetY)
            return new List<Vector2>();

        bool[,] visited = new bool[COLS, ROWS];
        Point[,] parent = new Point[COLS, ROWS];
        Queue<Point> queue = new Queue<Point>();

        visited[startX, startY] = true;
        queue.Enqueue(new Point(startX, startY));

        // 方向：上、右、下、左
        int[] dx = { 0, 1, 0, -1 };
        int[] dy = { -1, 0, 1, 0 };

        bool found = false;

        while (queue.Count > 0 && !found)
        {
            Point current = queue.Dequeue();

            for (int i = 0; i < 4; i++)
            {
                int nx = current.X + dx[i];
                int ny = current.Y + dy[i];

                if (nx < 0 || nx >= COLS || ny < 0 || ny >= ROWS)
                    continue;
                if (visited[nx, ny])
                    continue;

                // 检查墙壁
                bool blocked = false;
                if (i == 0 && _maze[current.X, current.Y].Top) blocked = true;      // 上
                else if (i == 1 && _maze[current.X, current.Y].Right) blocked = true; // 右
                else if (i == 2 && _maze[current.X, current.Y].Bottom) blocked = true; // 下
                else if (i == 3 && _maze[current.X, current.Y].Left) blocked = true;   // 左

                if (blocked)
                    continue;

                visited[nx, ny] = true;
                parent[nx, ny] = current;

                if (nx == targetX && ny == targetY)
                {
                    found = true;
                    break;
                }

                queue.Enqueue(new Point(nx, ny));
            }
        }

        if (!found)
            return new List<Vector2>();

        // 重建路径
        List<Vector2> path = new List<Vector2>();
        Point cur = new Point(targetX, targetY);
        while (!(cur.X == startX && cur.Y == startY))
        {
            path.Insert(0, new Vector2(cur.X * CELL_SIZE + CELL_SIZE / 2, cur.Y * CELL_SIZE + CELL_SIZE / 2));
            cur = parent[cur.X, cur.Y];
        }

        return path;
    }

    private void StartGame()
    {
        GenerateMaze();

        _player = new Rectangle(CELL_SIZE + 2, CELL_SIZE + 2, CELL_SIZE - 8, CELL_SIZE - 8);
        _npc = new Rectangle((COLS - 2) * CELL_SIZE + 2, (ROWS - 2) * CELL_SIZE + 2, CELL_SIZE - 8, CELL_SIZE - 8);

        _coins.Clear();
        Random rand = new Random();
        for (int i = 0; i < TOTAL_COINS; i++)
        {
            int cx, cy;
            do
            {
                cx = rand.Next(COLS);
                cy = rand.Next(ROWS);
            } while (_maze[cx, cy].AllWalls() || (cx == 1 && cy == 1) || (cx == COLS - 2 && cy == ROWS - 2));

            _coins.Add(new Coin
            {
                X = cx * CELL_SIZE + CELL_SIZE / 4,
                Y = cy * CELL_SIZE + CELL_SIZE / 4,
                Rect = new Rectangle(cx * CELL_SIZE + CELL_SIZE / 4, cy * CELL_SIZE + CELL_SIZE / 4, CELL_SIZE / 2, CELL_SIZE / 2),
                Collected = false
            });
        }

        _score = 0;
        _state = GameState.Playing;
        _moveDirection = Vector2.Zero;
        _npcPath.Clear();
    }

    protected override void Update(GameTime gameTime)
    {
        float deltaTime = (float)gameTime.ElapsedGameTime.TotalSeconds;
        KeyboardState keyboard = Keyboard.GetState();

        // 开始/重启
        if (_state == GameState.Start && keyboard.IsKeyDown(Keys.Enter))
        {
            StartGame();
        }
        if ((_state == GameState.GameOver || _state == GameState.Victory) && keyboard.IsKeyDown(Keys.Enter))
        {
            StartGame();
        }

        if (_state == GameState.Playing)
        {
            // 玩家输入
            _moveDirection = Vector2.Zero;
            if (keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up)) _moveDirection.Y -= 1;
            if (keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down)) _moveDirection.Y += 1;
            if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left)) _moveDirection.X -= 1;
            if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right)) _moveDirection.X += 1;

            if (_moveDirection != Vector2.Zero)
            {
                _moveDirection.Normalize();
                Rectangle newRect = _player;
                newRect.X += (int)(_moveDirection.X * _playerSpeed * deltaTime);
                if (CanMoveTo(newRect)) _player.X = newRect.X;

                newRect = _player;
                newRect.Y += (int)(_moveDirection.Y * _playerSpeed * deltaTime);
                if (CanMoveTo(newRect)) _player.Y = newRect.Y;
            }

            // NPC 寻路更新
            _npcPathTimer += deltaTime;
            if (_npcPathTimer >= NPC_PATH_UPDATE_INTERVAL)
            {
                _npcPathTimer = 0;
                Vector2 npcCenter = new Vector2(_npc.X + _npc.Width / 2, _npc.Y + _npc.Height / 2);
                Vector2 playerCenter = new Vector2(_player.X + _player.Width / 2, _player.Y + _player.Height / 2);
                _npcPath = FindPath(npcCenter, playerCenter);
                _pathIndex = 0;
            }

            // NPC 移动
            if (_npcPath.Count > 0 && _pathIndex < _npcPath.Count)
            {
                Vector2 target = _npcPath[_pathIndex];
                Vector2 npcCenter = new Vector2(_npc.X + _npc.Width / 2, _npc.Y + _npc.Height / 2);
                Vector2 direction = target - npcCenter;
                float distance = direction.Length();

                if (distance < _npcSpeed * deltaTime + 1)
                {
                    _pathIndex++;
                }
                else
                {
                    direction.Normalize();
                    Rectangle newRect = _npc;
                    newRect.X += (int)(direction.X * _npcSpeed * deltaTime);
                    if (CanMoveTo(newRect)) _npc.X = newRect.X;

                    newRect = _npc;
                    newRect.Y += (int)(direction.Y * _npcSpeed * deltaTime);
                    if (CanMoveTo(newRect)) _npc.Y = newRect.Y;
                }
            }

            // 金币收集
            foreach (var coin in _coins)
            {
                if (!coin.Collected && _player.Intersects(coin.Rect))
                {
                    coin.Collected = true;
                    _score += 10;
                }
            }

            // 胜利判定
            bool allCollected = true;
            foreach (var coin in _coins)
                if (!coin.Collected) { allCollected = false; break; }
            if (allCollected) _state = GameState.Victory;

            // 碰撞判定（被抓住）
            if (_player.Intersects(_npc)) _state = GameState.GameOver;
        }

        _prevKeyboard = keyboard;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.Black);

        _spriteBatch.Begin();

        if (_state == GameState.Start)
        {
            // 开始画面只显示一个简单的提示方块
            _spriteBatch.DrawRectangle(COLS * CELL_SIZE / 2 - 100, ROWS * CELL_SIZE / 2 - 20, 200, 40, Color.White);
        }
        else if (_state == GameState.Playing)
        {
            // 画迷宫墙壁
            for (int x = 0; x < COLS; x++)
            {
                for (int y = 0; y < ROWS; y++)
                {
                    Cell cell = _maze[x, y];
                    int left = x * CELL_SIZE;
                    int top = y * CELL_SIZE;

                    if (cell.Top)
                        _spriteBatch.DrawRectangle(left, top, CELL_SIZE, 2, Color.DarkBlue);
                    if (cell.Bottom)
                        _spriteBatch.DrawRectangle(left, top + CELL_SIZE - 2, CELL_SIZE, 2, Color.DarkBlue);
                    if (cell.Left)
                        _spriteBatch.DrawRectangle(left, top, 2, CELL_SIZE, Color.DarkBlue);
                    if (cell.Right)
                        _spriteBatch.DrawRectangle(left + CELL_SIZE - 2, top, 2, CELL_SIZE, Color.DarkBlue);
                }
            }

            // 画金币
            foreach (var coin in _coins)
                if (!coin.Collected)
                    _spriteBatch.Draw(_coinTexture, coin.Rect, Color.White);

            // 画玩家和NPC
            _spriteBatch.Draw(_playerTexture, _player, Color.White);
            _spriteBatch.Draw(_npcTexture, _npc, Color.White);
        }
        else if (_state == GameState.GameOver)
        {
            // 游戏结束显示红色方块
            _spriteBatch.DrawRectangle(COLS * CELL_SIZE / 2 - 80, ROWS * CELL_SIZE / 2 - 20, 160, 40, Color.Red);
        }
        else if (_state == GameState.Victory)
        {
            // 胜利显示绿色方块
            _spriteBatch.DrawRectangle(COLS * CELL_SIZE / 2 - 80, ROWS * CELL_SIZE / 2 - 20, 160, 40, Color.Green);
        }

        _spriteBatch.End();
        base.Draw(gameTime);
    }
}

// 扩展方法：在 SpriteBatch 上画矩形
public static class SpriteBatchExtensions
{
    private static Texture2D _pixel;
    public static void DrawRectangle(this SpriteBatch spriteBatch, int x, int y, int width, int height, Color color)
    {
        if (_pixel == null)
        {
            _pixel = new Texture2D(spriteBatch.GraphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }
        spriteBatch.Draw(_pixel, new Rectangle(x, y, width, height), color);
    }
}