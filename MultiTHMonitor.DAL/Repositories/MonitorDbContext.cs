using Microsoft.EntityFrameworkCore;
using MultiTHMonitor.Core.Configs;
using MultiTHMonitor.Core.Constants;
using MultiTHMonitor.Core.Entities;

namespace MultiTHMonitor.DAL.Repositories;

/// <summary>
/// SQLite 数据库上下文：统一管理实体映射与连接。
/// </summary>
public class MonitorDbContext : DbContext
{
    private readonly string _connectionString;

    /// <summary>
    /// 使用默认数据库路径创建上下文。
    /// </summary>
    public MonitorDbContext()
        : this(AppConst.DefaultDatabasePath)
    {
    }

    /// <summary>
    /// 使用指定数据库文件路径创建上下文。
    /// </summary>
    /// <param name="databasePath">SQLite 文件路径。</param>
    public MonitorDbContext(string databasePath)
        : this(new ConnectionStringsConfig { DataSource = databasePath })
    {
    }

    /// <summary>
    /// 使用依赖注入传入的选项创建上下文（AddDbContext 注册时 EF 会选用此构造函数）。
    /// </summary>
    /// <param name="options">EF 上下文选项（已含连接串）。</param>
    public MonitorDbContext(DbContextOptions<MonitorDbContext> options)
        : base(options)
    {
        // 选项已配置连接串，OnConfiguring 不会再执行；此处仅为满足只读字段初始化。
        _connectionString = BuildConnectionString(AppConfiguration.ConnectionStrings);
    }

    /// <summary>
    /// 使用完整连接配置（含账号密码）创建上下文。
    /// </summary>
    /// <param name="connectionConfig">数据库连接配置。</param>
    public MonitorDbContext(ConnectionStringsConfig connectionConfig)
    {
        _connectionString = BuildConnectionString(connectionConfig);
    }

    /// <summary>根据连接配置构建 SQLite 连接串（含账号密码字段）。</summary>
    private static string BuildConnectionString(ConnectionStringsConfig config)
    {
        var path = string.IsNullOrWhiteSpace(config.DataSource)
            ? AppConst.DefaultDatabasePath
            : config.DataSource;

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        return new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
        {
            DataSource = path,
            // 标准 SQLite 会忽略以下账号密码；切换 SQLCipher 时自动生效。
            Password = string.IsNullOrEmpty(config.Password) ? string.Empty : config.Password,
            DefaultTimeout = 30,
        }.ToString();
    }

    /// <summary>采集设备表。</summary>
    public DbSet<DeviceEntity> DevicesEntity => Set<DeviceEntity>();

    /// <summary>用户表。</summary>
    public DbSet<UserEntity> UsersEntity => Set<UserEntity>();

    /// <summary>菜单表。</summary>
    public DbSet<MenuEntity> MenusEntity => Set<MenuEntity>();

    /// <summary>用户菜单权限关联表。</summary>
    public DbSet<UserMenuPermissionEntity> UserMenuPermissions => Set<UserMenuPermissionEntity>();

    /// <summary>设备分组表。</summary>
    public DbSet<GroupEntity> GroupEntity => Set<GroupEntity>();

    /// <summary>分组变量表。</summary>
    public DbSet<VariableEntity> VariableEntity => Set<VariableEntity>();

    /// <summary>系统日志表。</summary>
    public DbSet<LogEntity> LogsEntity => Set<LogEntity>();

    /// <summary>配方主表。</summary>
    public DbSet<RecipeEntity> RecipesEntity => Set<RecipeEntity>();

    /// <summary>配方子表（各站点高低限与报警启用）。</summary>
    public DbSet<RecipeItemEntity> RecipeItemsEntity => Set<RecipeItemEntity>();

    /// <summary>历史采样表（站点温湿度历史记录）。</summary>
    public DbSet<HistorySampleEntity> HistorySamplesEntity => Set<HistorySampleEntity>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseSqlite(_connectionString);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // 设备
        modelBuilder.Entity<DeviceEntity>(e =>
        {
            e.ToTable("Devices");
            e.HasKey(x => x.Id);
            e.Property(x => x.DeviceNo).IsRequired().HasMaxLength(64);
            e.Property(x => x.Name).HasMaxLength(128);
            e.Property(x => x.Address).HasMaxLength(256);
            e.HasIndex(x => x.DeviceNo).IsUnique();
        });

        // 用户
        modelBuilder.Entity<UserEntity>(e =>
        {
            e.ToTable("Users");
            e.HasKey(x => x.Id);
            e.Property(x => x.UserName).IsRequired().HasMaxLength(64);
            e.Property(x => x.Password).IsRequired().HasMaxLength(256);
            e.Property(x => x.DisplayName).HasMaxLength(128);
            e.HasIndex(x => x.UserName).IsUnique();
        });

        // 菜单
        modelBuilder.Entity<MenuEntity>(e =>
        {
            e.ToTable("Menus");
            e.HasKey(x => x.Id);
            e.Property(x => x.MenuCode).IsRequired().HasMaxLength(64);
            e.Property(x => x.Name).IsRequired().HasMaxLength(128);
            e.Property(x => x.Url).HasMaxLength(256);
            e.Property(x => x.Icon).HasMaxLength(128);
            e.HasIndex(x => x.MenuCode).IsUnique();
        });

        // 用户菜单权限关联
        modelBuilder.Entity<UserMenuPermissionEntity>(e =>
        {
            e.ToTable("UserMenuPermissions");
            e.HasKey(x => x.Id);

            e.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Menu)
                .WithMany()
                .HasForeignKey(x => x.MenuId)
                .OnDelete(DeleteBehavior.Cascade);

            // 同一用户对同一菜单唯一授权
            e.HasIndex(x => new { x.UserId, x.MenuId }).IsUnique();
        });

        // 设备(1) -> 分组(N)
        modelBuilder.Entity<GroupEntity>(e =>
        {
            e.ToTable("Groups");
            e.HasKey(x => x.Id);
            e.Property(x => x.GroupName).IsRequired().HasMaxLength(128);
            e.Property(x => x.DeviceName).HasMaxLength(128);
            e.Property(x => x.StoreArea).HasMaxLength(64);
            e.Property(x => x.Remark).HasMaxLength(256);

            e.HasOne(x => x.Device)             // 分组有一个设备
                .WithMany(d => d.Groups)        // 设备有多个分组
                .HasForeignKey(x => x.DeviceId) // 外键在分组表
                .OnDelete(DeleteBehavior.Cascade);
        });

        // 分组(1) -> 变量(N)
        modelBuilder.Entity<VariableEntity>(e =>
        {
            e.ToTable("Variables");
            e.HasKey(x => x.Id);
            e.Property(x => x.VariableName).IsRequired().HasMaxLength(128);
            e.Property(x => x.GroupName).HasMaxLength(128);
            e.Property(x => x.DataType).HasMaxLength(32);
            e.Property(x => x.Remark).HasMaxLength(256);

            e.HasOne(x => x.Group)              // 变量有一个分组
                .WithMany(g => g.Variables)     // 分组有多个变量
                .HasForeignKey(x => x.GroupId)  // 外键在变量表
                .OnDelete(DeleteBehavior.Cascade);
        });

        // 系统日志
        modelBuilder.Entity<LogEntity>(e =>
        {
            e.ToTable("Logs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Level).HasConversion<int>();
            e.Property(x => x.Message).IsRequired().HasMaxLength(1024);
            e.Property(x => x.Source).HasMaxLength(128);
            e.Property(x => x.OperatorName).HasMaxLength(128);
            e.HasIndex(x => x.CreatedAt);
        });

        // 配方主表
        modelBuilder.Entity<RecipeEntity>(e =>
        {
            e.ToTable("Recipes");
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired().HasMaxLength(64);
            e.Property(x => x.Description).HasMaxLength(256);
            e.HasIndex(x => x.Name);
        });

        // 配方子表：配方(1) -> 站点参数(N)
        modelBuilder.Entity<RecipeItemEntity>(e =>
        {
            e.ToTable("RecipeItems");
            e.HasKey(x => x.Id);
            e.Property(x => x.StationName).HasMaxLength(64);
            e.HasOne(x => x.Recipe)
                .WithMany(r => r.Items)
                .HasForeignKey(x => x.RecipeId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.RecipeId);
        });

        // 历史采样表：站点(ModuleNo) + 采样时间(SampleTime, UTC Unix 秒)
        modelBuilder.Entity<HistorySampleEntity>(e =>
        {
            e.ToTable("HistorySamples");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ModuleNo, x.SampleTime });
            e.HasIndex(x => x.SampleTime);
        });
    }
}
