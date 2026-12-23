using Microsoft.Data.Sqlite;

namespace HaoNav;

/// <summary>
/// 数据层：单文件 SQLite（App_Data/haonav.db）。
/// 支持单人多空间（haonav_spaces + space_id），同时向下兼容原站 TwoNav/OneNav 表结构。
/// </summary>
public sealed class NavDb : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly Lock _lock = new();
    private SqliteTransaction? _tx;
    public static readonly string DbPath =
        Path.Combine(AppContext.BaseDirectory, "App_Data", "haonav.db");

    public NavDb()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DbPath)!);
        _conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DbPath }.ToString());
        _conn.Open();
        // SQLite 引擎级性能与并发调优：WAL + NORMAL 同步 + 内存临时表 + 16MB 页缓存 + 64MB mmap
        Exec("""
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;
            PRAGMA temp_store = MEMORY;
            PRAGMA cache_size = -16000;
            PRAGMA mmap_size = 67108864;
            PRAGMA busy_timeout = 5000;
            """);
        Init();
    }

    private void Init()
    {
        Exec("""
            CREATE TABLE IF NOT EXISTS "haonav_spaces" (
                id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                slug TEXT(64) NOT NULL UNIQUE,
                name TEXT(64) NOT NULL,
                subtitle TEXT(128) DEFAULT '',
                description TEXT(256) DEFAULT '',
                icon TEXT(64) DEFAULT '',
                theme TEXT(32) DEFAULT '',
                banner TEXT(512) DEFAULT '',
                property INTEGER NOT NULL DEFAULT 0,
                weight INTEGER NOT NULL DEFAULT 0,
                is_default INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS "on_categorys" (
                "id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                "space_id" INTEGER NOT NULL DEFAULT 1,
                "name" TEXT(32) NOT NULL,
                "add_time" TEXT(10) NOT NULL,
                "up_time" TEXT(10) DEFAULT '',
                "weight" integer(3) NOT NULL DEFAULT 0,
                "property" integer(1) NOT NULL DEFAULT 0,
                "description" TEXT(128) DEFAULT '',
                "Icon" TEXT(128),
                "font_icon" TEXT(32),
                fid INTEGER DEFAULT 0 NOT NULL,
                UNIQUE ("space_id", "name")
            );
            CREATE TABLE IF NOT EXISTS "on_links" (
                "id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                "space_id" INTEGER NOT NULL DEFAULT 1,
                "fid" INTEGER(5) NOT NULL,
                "title" TEXT(64) NOT NULL,
                "url" TEXT(256) NOT NULL,
                "description" TEXT(256),
                "add_time" TEXT(10) NOT NULL,
                "up_time" TEXT(10),
                "weight" integer(3) NOT NULL DEFAULT 0,
                "property" integer(1) NOT NULL DEFAULT 0,
                "click" integer NOT NULL DEFAULT 0,
                topping INTEGER DEFAULT 0 NOT NULL,
                url_standby TEXT(256),
                iconurl TEXT(256),
                tagid INTEGER DEFAULT 0,
                check_status INTEGER DEFAULT 0,
                check_code INTEGER DEFAULT 0,
                check_ms INTEGER DEFAULT 0,
                check_time TEXT DEFAULT '',
                UNIQUE ("space_id", "url")
            );
            CREATE TABLE IF NOT EXISTS "on_options" (
                "id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                "key" TEXT(64) NOT NULL,
                "value" TEXT,
                "extend" TEXT
            );
            CREATE TABLE IF NOT EXISTS "haonav_admin" (
                username TEXT PRIMARY KEY,
                pwd_hash TEXT NOT NULL,
                salt TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS "haonav_link_urls" (
                id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                link_id INTEGER NOT NULL,
                url TEXT(512) NOT NULL,
                label TEXT(64) DEFAULT '',
                weight integer DEFAULT 0
            );
            """);

        // 扩展列（幂等）：兼容老库升级
        EnsureColumn("on_links", "check_status", "INTEGER DEFAULT 0");
        EnsureColumn("on_links", "check_code", "INTEGER DEFAULT 0");
        EnsureColumn("on_links", "check_ms", "INTEGER DEFAULT 0");
        EnsureColumn("on_links", "check_time", "TEXT DEFAULT ''");

        // 老单空间库平滑升级到多空间（重建约束 UNIQUE(space_id, name/url)，保留所有原 ID）
        UpgradeMultiSpaceSchema();

        Exec("""
            CREATE INDEX IF NOT EXISTS idx_cats_space ON on_categorys(space_id);
            CREATE INDEX IF NOT EXISTS idx_cats_space_sort ON on_categorys(space_id, property, weight DESC, id ASC);
            CREATE INDEX IF NOT EXISTS idx_links_fid ON on_links(fid);
            CREATE INDEX IF NOT EXISTS idx_links_space ON on_links(space_id);
            CREATE INDEX IF NOT EXISTS idx_links_space_sort ON on_links(space_id, property, topping DESC, weight DESC, id ASC);
            CREATE INDEX IF NOT EXISTS idx_link_urls_link ON haonav_link_urls(link_id, weight ASC, id ASC);
            """);

        // 种子默认空间
        if (QueryScalar("SELECT COUNT(*) FROM haonav_spaces") == 0)
        {
            Exec("""
                INSERT INTO haonav_spaces(id,slug,name,subtitle,description,icon,theme,banner,property,weight,is_default)
                VALUES(1,'home','主导航','综合常用导航','日常精选与常用网站导航','fa-home','','',0,100,1)
                """);
        }

        // 默认账号 admin / 123456（首次启动后请立即在后台修改）
        if (QueryScalar("SELECT COUNT(*) FROM haonav_admin") == 0)
        {
            var salt = Auth.RandomSalt();
            Exec("INSERT INTO haonav_admin(username,pwd_hash,salt) VALUES(@u,@h,@s)",
                ("@u", "admin"), ("@h", Auth.Pbkdf2("123456", salt)), ("@s", salt));
        }
        SeedOption("site_title", "开心导航");
        SeedOption("site_subtitle", "我的个人导航");
        SeedOption("site_logo", "");
        SeedOption("site_description", "基于 ASP.NET Core 的个人导航站");
        SeedOption("site_keyword", "导航,书签,搜索");
        SeedOption("site_footer", $"HaoNav · {DateTime.UtcNow.Year}");
        SeedOption("icon_api", "https://favicon.im/{host}?larger=true");
        SeedOption("site_private", "0");
        SeedOption("site_theme", "baisu");
        SeedOption("site_banner", "");
        SeedOption("site_weather_city", "上海");
        SeedOption("auth_secret", Auth.RandomToken());
        SeedOption("auth_token", Auth.RandomToken());
    }

    private void UpgradeMultiSpaceSchema()
    {
        var catCols = Query("PRAGMA table_info(on_categorys)", r => r.GetString(1));
        if (!catCols.Contains("space_id", StringComparer.OrdinalIgnoreCase))
        {
            InTransaction(() =>
            {
                Exec("""
                    CREATE TABLE "on_categorys_v2" (
                        "id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                        "space_id" INTEGER NOT NULL DEFAULT 1,
                        "name" TEXT(32) NOT NULL,
                        "add_time" TEXT(10) NOT NULL,
                        "up_time" TEXT(10) DEFAULT '',
                        "weight" integer(3) NOT NULL DEFAULT 0,
                        "property" integer(1) NOT NULL DEFAULT 0,
                        "description" TEXT(128) DEFAULT '',
                        "Icon" TEXT(128),
                        "font_icon" TEXT(32),
                        fid INTEGER DEFAULT 0 NOT NULL,
                        UNIQUE ("space_id", "name")
                    );
                    INSERT INTO on_categorys_v2(id,space_id,name,add_time,up_time,weight,property,description,Icon,font_icon,fid)
                    SELECT id,1,name,add_time,up_time,weight,property,description,Icon,font_icon,fid FROM on_categorys;
                    DROP TABLE on_categorys;
                    ALTER TABLE on_categorys_v2 RENAME TO on_categorys;
                    """);
            });
        }

        var linkCols = Query("PRAGMA table_info(on_links)", r => r.GetString(1));
        if (!linkCols.Contains("space_id", StringComparer.OrdinalIgnoreCase))
        {
            InTransaction(() =>
            {
                Exec("""
                    CREATE TABLE "on_links_v2" (
                        "id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                        "space_id" INTEGER NOT NULL DEFAULT 1,
                        "fid" INTEGER(5) NOT NULL,
                        "title" TEXT(64) NOT NULL,
                        "url" TEXT(256) NOT NULL,
                        "description" TEXT(256),
                        "add_time" TEXT(10) NOT NULL,
                        "up_time" TEXT(10),
                        "weight" integer(3) NOT NULL DEFAULT 0,
                        "property" integer(1) NOT NULL DEFAULT 0,
                        "click" integer NOT NULL DEFAULT 0,
                        topping INTEGER DEFAULT 0 NOT NULL,
                        url_standby TEXT(256),
                        iconurl TEXT(256),
                        tagid INTEGER DEFAULT 0,
                        check_status INTEGER DEFAULT 0,
                        check_code INTEGER DEFAULT 0,
                        check_ms INTEGER DEFAULT 0,
                        check_time TEXT DEFAULT '',
                        UNIQUE ("space_id", "url")
                    );
                    INSERT INTO on_links_v2(id,space_id,fid,title,url,description,add_time,up_time,weight,property,click,topping,url_standby,iconurl,tagid,check_status,check_code,check_ms,check_time)
                    SELECT id,1,fid,title,url,description,add_time,up_time,weight,property,click,topping,url_standby,iconurl,tagid,IFNULL(check_status,0),IFNULL(check_code,0),IFNULL(check_ms,0),IFNULL(check_time,'') FROM on_links;
                    DROP TABLE on_links;
                    ALTER TABLE on_links_v2 RENAME TO on_links;
                    """);
            });
        }
    }

    private void EnsureColumn(string table, string column, string decl)
    {
        var cols = Query($"PRAGMA table_info({table})", r => r.GetString(1));
        if (!cols.Contains(column, StringComparer.OrdinalIgnoreCase))
            Exec($"ALTER TABLE {table} ADD COLUMN {column} {decl}");
    }

    // ---------- 基础设施 ----------
    private void Exec(string sql, params (string, object?)[] ps)
    {
        lock (_lock)
        {
            using var cmd = _conn.CreateCommand();
            cmd.Transaction = _tx;
            cmd.CommandText = sql;
            foreach (var (k, v) in ps) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
            cmd.ExecuteNonQuery();
        }
    }

    private long QueryScalar(string sql, params (string, object?)[] ps)
    {
        lock (_lock)
        {
            using var cmd = _conn.CreateCommand();
            cmd.Transaction = _tx;
            cmd.CommandText = sql;
            foreach (var (k, v) in ps) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
            return Convert.ToInt64(cmd.ExecuteScalar() ?? 0L);
        }
    }

    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, params (string, object?)[] ps)
    {
        lock (_lock)
        {
            using var cmd = _conn.CreateCommand();
            cmd.Transaction = _tx;
            cmd.CommandText = sql;
            foreach (var (k, v) in ps) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
            using var r = cmd.ExecuteReader();
            var list = new List<T>();
            while (r.Read()) list.Add(map(r));
            return list;
        }
    }

    private T InTransaction<T>(Func<T> action)
    {
        lock (_lock)
        {
            using var tx = _conn.BeginTransaction();
            _tx = tx;
            try
            {
                var result = action();
                tx.Commit();
                return result;
            }
            catch
            {
                tx.Rollback();
                throw;
            }
            finally
            {
                _tx = null;
            }
        }
    }

    private void InTransaction(Action action) => InTransaction(() => { action(); return 0; });

    private void SeedOption(string key, string value)
    {
        if (QueryScalar("SELECT COUNT(*) FROM on_options WHERE key=@k", ("@k", key)) == 0)
            Exec("INSERT INTO on_options(key,value) VALUES(@k,@v)", ("@k", key), ("@v", value));
    }

    private static string Ts() => DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();

    // ---------- 空间（导航本） ----------
    private const string SpaceSelect =
        "SELECT id,slug,name,IFNULL(subtitle,''),IFNULL(description,''),IFNULL(icon,''),IFNULL(theme,''),IFNULL(banner,''),property,weight,is_default FROM haonav_spaces";

    private static Space MapSpace(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0), Slug = r.GetString(1), Name = r.GetString(2),
        Subtitle = r.GetString(3), Description = r.GetString(4), Icon = r.GetString(5),
        Theme = r.GetString(6), Banner = r.GetString(7), Property = r.GetInt32(8),
        Weight = r.GetInt32(9), IsDefault = r.GetInt32(10),
    };

    public List<Space> Spaces(bool isLoggedIn) => Query(
        SpaceSelect + (isLoggedIn ? " WHERE property IN (0,1)" : " WHERE property=0") +
        " ORDER BY is_default DESC, weight DESC, id ASC",
        MapSpace);

    public List<Space> SpacesAll()
    {
        var list = Query(SpaceSelect + " ORDER BY is_default DESC, weight DESC, id ASC", MapSpace);
        var catCounts = Query("SELECT space_id, COUNT(*) FROM on_categorys GROUP BY space_id", r => (r.GetInt32(0), r.GetInt32(1)))
            .ToDictionary(x => x.Item1, x => x.Item2);
        var linkStats = Query("SELECT space_id, COUNT(*), IFNULL(SUM(click),0) FROM on_links GROUP BY space_id", r => (r.GetInt32(0), r.GetInt32(1), r.GetInt64(2)))
            .ToDictionary(x => x.Item1, x => (x.Item2, x.Item3));
        foreach (var s in list)
        {
            s.CatCount = catCounts.GetValueOrDefault(s.Id, 0);
            if (linkStats.TryGetValue(s.Id, out var ls)) { s.LinkCount = ls.Item1; s.ClickCount = ls.Item2; }
        }
        return list;
    }

    public Space? ResolveSpace(string? slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
            return Query(SpaceSelect + " ORDER BY is_default DESC, weight DESC, id ASC LIMIT 1", MapSpace).FirstOrDefault();
        return Query(SpaceSelect + " WHERE LOWER(slug)=LOWER(@s) LIMIT 1", MapSpace, ("@s", slug.Trim())).FirstOrDefault();
    }

    public Space? GetSpaceById(int id) =>
        Query(SpaceSelect + " WHERE id=@id LIMIT 1", MapSpace, ("@id", id)).FirstOrDefault();

    public int DefaultSpaceId() =>
        ResolveSpace(null)?.Id ?? 1;

    public int AddSpace(Space s) => InTransaction(() =>
    {
        if (s.IsDefault == 1) Exec("UPDATE haonav_spaces SET is_default=0");
        Exec("""
            INSERT INTO haonav_spaces(slug,name,subtitle,description,icon,theme,banner,property,weight,is_default)
            VALUES(@slug,@name,@sub,@desc,@icon,@theme,@banner,@prop,@w,@def)
            """,
            ("@slug", s.Slug.Trim().ToLowerInvariant()), ("@name", s.Name.Trim()),
            ("@sub", s.Subtitle ?? ""), ("@desc", s.Description ?? ""), ("@icon", s.Icon ?? ""),
            ("@theme", s.Theme ?? ""), ("@banner", s.Banner ?? ""), ("@prop", s.Property),
            ("@w", s.Weight), ("@def", s.IsDefault));
        return (int)QueryScalar("SELECT last_insert_rowid()");
    });

    public void UpdateSpace(Space s) => InTransaction(() =>
    {
        if (s.IsDefault == 1) Exec("UPDATE haonav_spaces SET is_default=0 WHERE id<>@id", ("@id", s.Id));
        Exec("""
            UPDATE haonav_spaces
            SET slug=@slug,name=@name,subtitle=@sub,description=@desc,icon=@icon,theme=@theme,banner=@banner,property=@prop,weight=@w,is_default=@def
            WHERE id=@id
            """,
            ("@slug", s.Slug.Trim().ToLowerInvariant()), ("@name", s.Name.Trim()),
            ("@sub", s.Subtitle ?? ""), ("@desc", s.Description ?? ""), ("@icon", s.Icon ?? ""),
            ("@theme", s.Theme ?? ""), ("@banner", s.Banner ?? ""), ("@prop", s.Property),
            ("@w", s.Weight), ("@def", s.IsDefault), ("@id", s.Id));
        if (QueryScalar("SELECT COUNT(*) FROM haonav_spaces WHERE is_default=1") == 0)
            Exec("UPDATE haonav_spaces SET is_default=1 WHERE id=(SELECT id FROM haonav_spaces ORDER BY weight DESC,id ASC LIMIT 1)");
    });

    public bool DeleteSpace(int id) => InTransaction(() =>
    {
        if (QueryScalar("SELECT COUNT(*) FROM haonav_spaces") <= 1) return false;
        Exec("DELETE FROM haonav_link_urls WHERE link_id IN (SELECT id FROM on_links WHERE space_id=@id)", ("@id", id));
        Exec("DELETE FROM on_links WHERE space_id=@id", ("@id", id));
        Exec("DELETE FROM on_categorys WHERE space_id=@id", ("@id", id));
        Exec("DELETE FROM haonav_spaces WHERE id=@id", ("@id", id));
        if (QueryScalar("SELECT COUNT(*) FROM haonav_spaces WHERE is_default=1") == 0)
            Exec("UPDATE haonav_spaces SET is_default=1 WHERE id=(SELECT id FROM haonav_spaces ORDER BY weight DESC,id ASC LIMIT 1)");
        return true;
    });

    // ---------- 站点设置 ----------
    public SiteInfo GetSite()
    {
        var kv = Query("SELECT key,value FROM on_options WHERE key LIKE 'site_%' OR key IN ('icon_api','site_theme')",
            r => (r.GetString(0), r.GetString(1)));
        var map = new Dictionary<string, string>();
        foreach (var (k, v) in kv) map[k] = v;
        string Get(string k, string d) => map.TryGetValue(k, out var v) && !string.IsNullOrEmpty(v) ? v : d;
        return new SiteInfo
        {
            Title = Get("site_title", "开心导航"),
            SubTitle = Get("site_subtitle", "我的个人导航"),
            Logo = Get("site_logo", ""),
            Description = Get("site_description", ""),
            Keyword = Get("site_keyword", "导航,书签,搜索"),
            Footer = Get("site_footer", ""),
            IconApi = Get("icon_api", "https://favicon.im/{host}?larger=true"),
            Theme = Get("site_theme", "baisu"),
            Banner = Get("site_banner", ""),
            WeatherCity = Get("site_weather_city", "上海"),
            Private = int.TryParse(Get("site_private", "0"), out var p) ? p : 0,
        };
    }

    public void SetSite(SiteInfo s) => InTransaction(() =>
    {
        var pairs = new Dictionary<string, string>
        {
            ["site_title"] = s.Title, ["site_subtitle"] = s.SubTitle, ["site_logo"] = s.Logo,
            ["site_description"] = s.Description, ["site_keyword"] = s.Keyword,
            ["site_footer"] = s.Footer, ["icon_api"] = s.IconApi, ["site_private"] = s.Private.ToString(),
            ["site_theme"] = string.IsNullOrWhiteSpace(s.Theme) ? "baisu" : s.Theme,
            ["site_banner"] = s.Banner ?? "",
            ["site_weather_city"] = string.IsNullOrWhiteSpace(s.WeatherCity) ? "上海" : s.WeatherCity.Trim(),
        };
        foreach (var (k, v) in pairs)
            Exec("UPDATE on_options SET value=@v WHERE key=@k; INSERT INTO on_options(key,value) SELECT @k,@v WHERE (SELECT changes()=0)", ("@v", v), ("@k", k));
    });

    public string GetOption(string key) =>
        Query("SELECT value FROM on_options WHERE key=@k", r => r.GetString(0), ("@k", key)).FirstOrDefault() ?? "";

    public void SetOption(string key, string value) =>
        Exec("UPDATE on_options SET value=@v WHERE key=@k; INSERT INTO on_options(key,value) SELECT @k,@v WHERE (SELECT changes()=0)",
            ("@v", value), ("@k", key));

    // ---------- 分类 ----------
    private const string CatSelect =
        "SELECT id,space_id,name,add_time,IFNULL(up_time,''),weight,property,IFNULL(description,''),IFNULL(Icon,''),IFNULL(font_icon,''),fid FROM on_categorys";

    public List<Category> Categories(bool isLoggedIn, int spaceId) => Query(
        CatSelect + " WHERE space_id=@sid" +
        (isLoggedIn ? " AND property IN (0,1)" : " AND property=0") +
        " ORDER BY weight DESC,id ASC",
        MapCategory, ("@sid", spaceId));

    /// <summary>管理端：全部条目（含隐藏 property=2）；spaceId=0 返回全部空间</summary>
    public List<Category> CategoriesAll(int spaceId = 0)
    {
        var sql = CatSelect + (spaceId > 0 ? " WHERE space_id=@sid" : "") + " ORDER BY space_id ASC, weight DESC, id ASC";
        return Query(sql, MapCategory, ("@sid", spaceId));
    }

    private static Category MapCategory(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0), SpaceId = r.GetInt32(1), Name = r.GetString(2), AddTime = r.GetString(3),
        UpTime = r.GetString(4), Weight = r.GetInt32(5), Property = r.GetInt32(6),
        Description = r.GetString(7), Icon = r.GetString(8), FontIcon = r.GetString(9), Fid = r.GetInt32(10),
    };

    public int AddCategory(Category c)
    {
        var sid = c.SpaceId > 0 ? c.SpaceId : DefaultSpaceId();
        lock (_lock)
        {
            Exec("INSERT INTO on_categorys(space_id,name,add_time,up_time,weight,property,description,Icon,font_icon,fid) VALUES(@sid,@n,@t,@t,@w,@p,@d,@i,@f,@fid)",
                ("@sid", sid), ("@n", c.Name), ("@t", Ts()), ("@w", c.Weight), ("@p", c.Property),
                ("@d", c.Description ?? ""), ("@i", c.Icon ?? ""), ("@f", c.FontIcon ?? ""), ("@fid", c.Fid));
            return (int)QueryScalar("SELECT last_insert_rowid()");
        }
    }

    public void UpdateCategory(Category c)
    {
        var sid = c.SpaceId > 0 ? c.SpaceId : DefaultSpaceId();
        Exec("UPDATE on_categorys SET space_id=@sid,name=@n,weight=@w,property=@p,description=@d,Icon=@i,font_icon=@f,fid=@fid,up_time=@t WHERE id=@id",
            ("@sid", sid), ("@n", c.Name), ("@w", c.Weight), ("@p", c.Property), ("@d", c.Description ?? ""),
            ("@i", c.Icon ?? ""), ("@f", c.FontIcon ?? ""), ("@fid", c.Fid == c.Id ? 0 : c.Fid), ("@t", Ts()), ("@id", c.Id));
    }

    public void DeleteCategory(int id) => InTransaction(() =>
    {
        Exec("DELETE FROM haonav_link_urls WHERE link_id IN (SELECT id FROM on_links WHERE fid=@id)", ("@id", id));
        Exec("DELETE FROM on_links WHERE fid=@id", ("@id", id));
        Exec("UPDATE on_categorys SET fid=0 WHERE fid=@id", ("@id", id));
        Exec("DELETE FROM on_categorys WHERE id=@id", ("@id", id));
    });

    // ---------- 链接 ----------
    private const string LinkSelect =
        "SELECT id,space_id,fid,title,url,IFNULL(description,''),add_time,IFNULL(up_time,''),weight,property,click,topping,IFNULL(iconurl,''),IFNULL(check_status,0),IFNULL(check_code,0),IFNULL(check_ms,0),IFNULL(check_time,'') FROM on_links";

    public List<Link> Links(bool isLoggedIn, int spaceId, int fid = 0, string kw = "")
    {
        var sql = LinkSelect + " WHERE space_id=@sid";
        sql += isLoggedIn ? " AND property IN (0,1)" : " AND property=0";
        if (fid > 0) sql += " AND fid=@fid";
        if (!string.IsNullOrEmpty(kw)) sql += " AND (title LIKE @kw OR url LIKE @kw OR IFNULL(description,'') LIKE @kw)";
        sql += " ORDER BY topping DESC,weight DESC,id ASC";
        return AttachUrls(Query(sql, MapLink, ("@sid", spaceId), ("@fid", (long)fid), ("@kw", $"%{kw}%")));
    }

    /// <summary>管理端：全部链接（含隐藏 property=2）；spaceId=0 返回全部空间</summary>
    public List<Link> LinksAll(int spaceId = 0, int fid = 0, string kw = "")
    {
        var sql = LinkSelect + " WHERE 1=1";
        if (spaceId > 0) sql += " AND space_id=@sid";
        if (fid > 0) sql += " AND fid=@fid";
        if (!string.IsNullOrEmpty(kw)) sql += " AND (title LIKE @kw OR url LIKE @kw OR IFNULL(description,'') LIKE @kw)";
        sql += " ORDER BY topping DESC,weight DESC,id ASC";
        return AttachUrls(Query(sql, MapLink, ("@sid", spaceId), ("@fid", (long)fid), ("@kw", $"%{kw}%")));
    }

    /// <summary>跨空间全局搜索（仅返回当前权限可见的空间、分类与书签）</summary>
    public List<GlobalSearchHit> GlobalSearch(bool isLoggedIn, string kw, int excludeSpaceId = 0)
    {
        if (string.IsNullOrWhiteSpace(kw)) return new();
        var propCond = isLoggedIn ? "IN (0,1)" : "=0";
        var sql = $"""
            SELECT l.id, l.title, l.url, IFNULL(l.description,''), IFNULL(l.iconurl,''),
                   s.id, s.slug, s.name, IFNULL(c.name,'')
            FROM on_links l
            JOIN haonav_spaces s ON s.id = l.space_id
            LEFT JOIN on_categorys c ON c.id = l.fid
            WHERE s.property {propCond}
              AND l.property {propCond}
              AND (c.id IS NULL OR c.property {propCond})
              {(excludeSpaceId > 0 ? "AND l.space_id <> @ex" : "")}
              AND (l.title LIKE @kw OR l.url LIKE @kw OR IFNULL(l.description,'') LIKE @kw)
            ORDER BY l.topping DESC, l.click DESC, l.id ASC
            LIMIT 30
            """;
        return Query(sql, r => new GlobalSearchHit
        {
            Id = r.GetInt32(0), Title = r.GetString(1), Url = r.GetString(2),
            Description = r.GetString(3), IconUrl = r.GetString(4),
            SpaceId = r.GetInt32(5), SpaceSlug = r.GetString(6), SpaceName = r.GetString(7),
            CatName = r.GetString(8),
        }, ("@ex", excludeSpaceId), ("@kw", $"%{kw.Trim()}%"));
    }

    private static Link MapLink(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0), SpaceId = r.GetInt32(1), Fid = r.GetInt32(2), Title = r.GetString(3), Url = r.GetString(4),
        Description = r.GetString(5), AddTime = r.GetString(6), UpTime = r.GetString(7),
        Weight = r.GetInt32(8), Property = r.GetInt32(9), Click = r.GetInt64(10),
        Topping = r.GetInt32(11), IconUrl = r.GetString(12),
        CheckStatus = r.GetInt32(13), CheckCode = r.GetInt32(14), CheckMs = r.GetInt32(15), CheckTime = r.GetString(16),
    };

    /// <summary>把多地址挂到对应链接（一次查询避免 N+1）；urls[0] 为主地址</summary>
    private List<Link> AttachUrls(List<Link> links)
    {
        if (links.Count == 0) return links;
        var ids = string.Join(",", links.Select(l => l.Id));
        var extra = Query($"SELECT link_id,url,IFNULL(label,''),weight FROM haonav_link_urls WHERE link_id IN ({ids}) ORDER BY weight ASC,id ASC",
            r => (linkId: r.GetInt32(0), url: r.GetString(1), label: r.GetString(2), weight: r.GetInt32(3)));
        var byLink = extra.GroupBy(x => x.linkId).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var l in links)
        {
            l.Urls.Insert(0, new LinkUrl { Url = l.Url, Label = "主地址", Weight = 0, Primary = true });
            if (byLink.TryGetValue(l.Id, out var rest))
                foreach (var x in rest)
                    l.Urls.Add(new LinkUrl { Url = x.url, Label = string.IsNullOrEmpty(x.label) ? $"备用{l.Urls.Count}" : x.label, Weight = x.weight });
        }
        return links;
    }

    public int AddLink(Link l)
    {
        NormalizeUrls(l);
        var sid = l.SpaceId > 0 ? l.SpaceId : DefaultSpaceId();
        return InTransaction(() =>
        {
            var id = (int)QueryScalar("""
                INSERT INTO on_links(space_id,fid,title,url,description,add_time,up_time,weight,property,click,topping,url_standby,iconurl)
                VALUES(@sid,@fid,@t,@u,@d,@at,'',@w,@p,0,@tp,'',@iu)
                ON CONFLICT(space_id,url) DO UPDATE SET title=excluded.title,description=excluded.description,fid=excluded.fid,up_time=@at
                RETURNING id
                """,
                ("@sid", sid), ("@fid", l.Fid), ("@t", l.Title), ("@u", l.Url), ("@d", l.Description ?? ""),
                ("@at", Ts()), ("@w", l.Weight), ("@p", l.Property), ("@tp", l.Topping), ("@iu", l.IconUrl ?? ""));
            SaveUrls(id, l.Urls);
            return id;
        });
    }

    public void UpdateLink(Link l)
    {
        NormalizeUrls(l);
        var sid = l.SpaceId > 0 ? l.SpaceId : DefaultSpaceId();
        InTransaction(() =>
        {
            Exec("UPDATE on_links SET space_id=@sid,fid=@fid,title=@t,url=@u,description=@d,weight=@w,property=@p,topping=@tp,iconurl=@iu,up_time=@ut WHERE id=@id",
                ("@sid", sid), ("@fid", l.Fid), ("@t", l.Title), ("@u", l.Url), ("@d", l.Description ?? ""),
                ("@w", l.Weight), ("@p", l.Property), ("@tp", l.Topping),
                ("@iu", l.IconUrl ?? ""), ("@ut", Ts()), ("@id", l.Id));
            SaveUrls(l.Id, l.Urls);
        });
    }

    /// <summary>批量移动链接到目标空间和分类（目标空间已有同 URL 的自动跳过防冲突）</summary>
    public (int moved, int skipped) MoveLinks(List<int> ids, int targetSpaceId, int targetFid) => InTransaction(() =>
    {
        int moved = 0, skipped = 0;
        foreach (var id in ids.Distinct())
        {
            var url = Query("SELECT url FROM on_links WHERE id=@id", r => r.GetString(0), ("@id", id)).FirstOrDefault();
            if (url == null) continue;
            var dup = QueryScalar("SELECT COUNT(*) FROM on_links WHERE space_id=@sid AND url=@u AND id<>@id",
                ("@sid", targetSpaceId), ("@u", url), ("@id", id));
            if (dup > 0) { skipped++; continue; }
            Exec("UPDATE on_links SET space_id=@sid, fid=@fid, up_time=@t WHERE id=@id",
                ("@sid", targetSpaceId), ("@fid", targetFid), ("@t", Ts()), ("@id", id));
            moved++;
        }
        return (moved, skipped);
    });

    /// <summary>整理地址列表：仅保留 http/https 安全协议、去空去重、上限 20、主地址同步到 Url 字段</summary>
    private static void NormalizeUrls(Link l)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var urls = (l.Urls ?? new List<LinkUrl>())
            .Where(u => SecurityGuard.IsSafeHttpUrl(u.Url, out _))
            .Where(u => seen.Add(u.Url.Trim()))
            .Take(20)
            .ToList();
        if (urls.Count == 0 && SecurityGuard.IsSafeHttpUrl(l.Url, out _))
            urls.Insert(0, new LinkUrl { Url = l.Url.Trim() });
        if (urls.Count > 0) l.Url = urls[0].Url.Trim();
        l.Urls = urls;
    }

    private void SaveUrls(int linkId, List<LinkUrl> urls)
    {
        Exec("DELETE FROM haonav_link_urls WHERE link_id=@id", ("@id", linkId));
        for (var i = 1; i < urls.Count; i++) // 从 1 起：0 是主地址（存 on_links.url）
            Exec("INSERT INTO haonav_link_urls(link_id,url,label,weight) VALUES(@l,@u,@b,@w)",
                ("@l", linkId), ("@u", urls[i].Url.Trim()), ("@b", urls[i].Label ?? ""), ("@w", i));
    }

    public void DeleteLink(int id) => InTransaction(() =>
    {
        Exec("DELETE FROM haonav_link_urls WHERE link_id=@id", ("@id", id));
        Exec("DELETE FROM on_links WHERE id=@id", ("@id", id));
    });

    public void Click(int id) => Exec("UPDATE on_links SET click=click+1 WHERE id=@id", ("@id", id));

    /// <summary>批量写入内存聚合的点击计数（单事务大幅减少磁盘 I/O）</summary>
    public void AddClicksBatch(List<(int id, long delta)> batch) => InTransaction(() =>
    {
        foreach (var (id, delta) in batch)
            Exec("UPDATE on_links SET click=click+@d WHERE id=@id", ("@d", delta), ("@id", id));
    });

    /// <summary>待检测清单（按条件）</summary>
    public List<(int Id, string Url)> CheckTargets(List<int>? ids, int spaceId, int fid, bool deadOnly)
    {
        var sql = "SELECT id,url FROM on_links WHERE 1=1";
        if (ids is { Count: > 0 }) sql += " AND id IN (" + string.Join(",", ids) + ")";
        if (spaceId > 0) sql += " AND space_id=@sid";
        if (fid > 0) sql += " AND fid=@fid";
        if (deadOnly) sql += " AND check_status IN (2,3)";
        sql += " ORDER BY id ASC";
        return Query(sql, r => (r.GetInt32(0), r.GetString(1)), ("@sid", spaceId), ("@fid", (long)fid));
    }

    public void UpdateCheck(int id, int status, int code, int ms) =>
        Exec("UPDATE on_links SET check_status=@s,check_code=@c,check_ms=@m,check_time=@t WHERE id=@id",
            ("@s", status), ("@c", code), ("@m", ms), ("@t", Ts()), ("@id", id));

    /// <summary>检测状态统计（spaceId=0 全部空间）</summary>
    public Dictionary<string, long> CheckStats(int spaceId = 0)
    {
        var sql = "SELECT IFNULL(check_status,0) s, COUNT(*) c FROM on_links" +
                  (spaceId > 0 ? " WHERE space_id=@sid" : "") + " GROUP BY s";
        var rows = Query(sql, r => (r.GetInt32(0), r.GetInt64(1)), ("@sid", spaceId));
        var map = new Dictionary<string, long> { ["total"] = 0, ["ok"] = 0, ["dead"] = 0, ["timeout"] = 0, ["unknown"] = 0 };
        foreach (var (s, c) in rows)
        {
            map["total"] += c;
            map[s switch { 1 => "ok", 2 => "dead", 3 => "timeout", _ => "unknown" }] += c;
        }
        return map;
    }

    // ---------- 管理员（支持自定义用户名与防时序枚举校验） ----------
    private const string DummySalt = "00112233445566778899AABBCCDDEEFF";

    public string GetAdminUsername() =>
        Query("SELECT username FROM haonav_admin LIMIT 1", r => r.GetString(0)).FirstOrDefault() ?? "admin";

    public bool IsDefaultPassword()
    {
        var u = GetAdminUsername();
        return VerifyPassword(u, "123456");
    }

    public bool VerifyPassword(string user, string password)
    {
        var row = Query("SELECT pwd_hash,salt FROM haonav_admin WHERE username=@u",
            r => (r.GetString(0), r.GetString(1)), ("@u", (user ?? "").Trim())).FirstOrDefault();
        if (row == default)
        {
            // 即使用户名不存在仍执行一次同迭代 PBKDF2，防止通过响应耗时枚举有效用户名
            _ = Auth.Pbkdf2(password ?? "", DummySalt);
            return false;
        }
        return Auth.FixedEquals(Auth.Pbkdf2(password ?? "", row.Item2), row.Item1);
    }

    public void ChangePassword(string user, string newPassword)
    {
        var salt = Auth.RandomSalt();
        Exec("UPDATE haonav_admin SET pwd_hash=@h,salt=@s WHERE username=@u",
            ("@h", Auth.Pbkdf2(newPassword, salt)), ("@s", salt), ("@u", user));
    }

    /// <summary>原子修改管理员用户名和/或密码</summary>
    public string UpdateCredentials(string currentUser, string newUser, string? newPassword) => InTransaction(() =>
    {
        var targetUser = newUser.Trim();
        if (!string.IsNullOrEmpty(newPassword))
        {
            var salt = Auth.RandomSalt();
            Exec("UPDATE haonav_admin SET username=@nu, pwd_hash=@h, salt=@s WHERE username=@ou",
                ("@nu", targetUser), ("@h", Auth.Pbkdf2(newPassword, salt)), ("@s", salt), ("@ou", currentUser));
        }
        else if (!targetUser.Equals(currentUser, StringComparison.Ordinal))
        {
            Exec("UPDATE haonav_admin SET username=@nu WHERE username=@ou",
                ("@nu", targetUser), ("@ou", currentUser));
        }
        return targetUser;
    });

    public void Dispose() => _conn.Dispose();
}
