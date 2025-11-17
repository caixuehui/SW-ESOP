namespace Esop.Api.Infrastructure
{
    /// <summary>
    /// ESOP 自定义配置（appsettings.json: Esop 节）
    /// </summary>
    public class EsopSettings
    {
        /// <summary>
        /// 文档静态目录（默认 Content）
        /// </summary>
        public string ContentRoot { get; set; } = "Content";

        /// <summary>
        /// 文档推广相关设置
        /// </summary>
        public PromoteSettings Promote { get; set; } = new PromoteSettings();

        /// <summary>
        /// 上传相关设置
        /// </summary>
        public UploadSettings Upload { get; set; } = new UploadSettings();
    }

    /// <summary>
    /// 文档推广设置
    /// </summary>
    public class PromoteSettings
    {
        /// <summary>
        /// 允许在目标版本文件尚未入库（缺少 DocumentVersions）的情况下执行推广。
        /// 为 true 时，推广不会阻断，但队列中对应文档会处于 pending，直到版本入库。
        /// </summary>
        public bool AllowMissingVersion { get; set; } = false;

        /// <summary>
        /// 预留：是否尝试自动创建下载作业（需要可靠的映射规则，否则可能失败）。默认关闭。
        /// </summary>
        public bool EnsureJob { get; set; } = false;
    }

    /// <summary>
    /// 上传设置
    /// </summary>
    public class UploadSettings
    {
        /// <summary>
        /// 最大大小（MB），默认 200
        /// </summary>
        public int MaxSizeMB { get; set; } = 200;
        /// <summary>
        /// 落盘与对外访问的路径模板（以 /content 开头），支持占位符：{DocType} {Code} {Version}
        /// 例如：/content/docs/{DocType}/{Code}_v{Version}.pdf
        /// </summary>
        public string PathTemplate { get; set; } = "/content/docs/{DocType}/{Code}_v{Version}.pdf";
        /// <summary>
        /// 允许的路径模板前缀（用于校验 PathTemplate 与上传覆盖 pathTemplate 参数），默认 /content。
        /// 若前端传入的 pathTemplate 或配置的 PathTemplate 不以该前缀开头则拒绝。
        /// </summary>
        public string AllowedPathPrefix { get; set; } = "/content";
    }
}
