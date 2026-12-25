using System.Net;

namespace BuyOff.Services
{
    public class FtpService
    {
        private readonly IConfiguration _config;

        public FtpService(IConfiguration config)
        {
            _config = config;
        }

        public async Task<string> UploadFile(IFormFile file, string modelName)
        {
            var settings = _config.GetSection("FtpSettings");
            string cleanModelName = string.Join("_", modelName.Split(Path.GetInvalidFileNameChars())).Replace(" ", "_");
            string fileName = Guid.NewGuid().ToString() + Path.GetExtension(file.FileName);

            string ftpServer = settings["Server"];
            string basePath = settings["BasePath"];
            string user = settings["Username"];
            string pass = settings["Password"];
            await EnsureDirectoryExists(ftpServer, basePath, cleanModelName, user, pass);

            string relativePath = $"{cleanModelName}/{fileName}";
            string uploadUrl = $"{ftpServer.TrimEnd('/')}/{basePath.Trim('/')}/{relativePath}";

            try
            {
                FtpWebRequest request = (FtpWebRequest)WebRequest.Create(uploadUrl);
                request.Method = WebRequestMethods.Ftp.UploadFile;
                request.Credentials = new NetworkCredential(user, pass);
                request.UsePassive = true;
                request.KeepAlive = false;

                using (var stream = file.OpenReadStream())
                using (var ftpStream = await request.GetRequestStreamAsync())
                {
                    await stream.CopyToAsync(ftpStream);
                }

                return relativePath;
            }
            catch (WebException ex)
            {
                if (ex.Response is FtpWebResponse response && response.StatusCode == FtpStatusCode.ActionNotTakenFileUnavailableOrBusy)
                {
                    await CreateFtpDirectory(ftpServer, basePath, cleanModelName, user, pass);
                    FtpWebRequest retryRequest = (FtpWebRequest)WebRequest.Create(uploadUrl);
                    retryRequest.Method = WebRequestMethods.Ftp.UploadFile;
                    retryRequest.Credentials = new NetworkCredential(user, pass);

                    using (var stream = file.OpenReadStream())
                    using (var ftpStream = await retryRequest.GetRequestStreamAsync())
                    {
                        await stream.CopyToAsync(ftpStream);
                    }
                }
                else { throw; }
            }
            return relativePath;
        }
        private async Task EnsureDirectoryExists(string server, string baseP, string folder, string u, string p)
        {
            string folderUrl = $"{server.TrimEnd('/')}/{baseP.Trim('/')}/{folder}";

            try
            {
                FtpWebRequest request = (FtpWebRequest)WebRequest.Create(folderUrl);
                request.Method = WebRequestMethods.Ftp.MakeDirectory;
                request.Credentials = new NetworkCredential(u, p);
                using (var resp = (FtpWebResponse)await request.GetResponseAsync()) { }
            }
            catch (WebException ex)
            {
                if (ex.Response is FtpWebResponse response)
                {
                    if (response.StatusCode == FtpStatusCode.ActionNotTakenFileUnavailable)
                    {
                        return;
                    }
                }
            }
        }
        private async Task CreateFtpDirectory(string server, string baseP, string folder, string u, string p)
        {
            try
            {
                WebRequest request = WebRequest.Create($"{server}{baseP}{folder}");
                request.Method = WebRequestMethods.Ftp.MakeDirectory;
                request.Credentials = new NetworkCredential(u, p);
                using var resp = (FtpWebResponse)await request.GetResponseAsync();
            }
            catch {  }
        }
        public async Task<bool> DeleteFile(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return false;

            var settings = _config.GetSection("FtpSettings");
            string ftpServer = settings["Server"];
            string basePath = settings["BasePath"];
            string user = settings["Username"];
            string pass = settings["Password"];

            string deleteUrl = $"{ftpServer}{basePath}{relativePath}";

            try
            {
                FtpWebRequest request = (FtpWebRequest)WebRequest.Create(deleteUrl);
                request.Method = WebRequestMethods.Ftp.DeleteFile;
                request.Credentials = new NetworkCredential(user, pass);

                using (FtpWebResponse response = (FtpWebResponse)await request.GetResponseAsync())
                {
                    return response.StatusCode == FtpStatusCode.FileActionOK;
                }
            }
            catch (Exception ex)
            {

                Console.WriteLine($"FTP Delete Error: {ex.Message}");
                return false;
            }
        }
    }
}
