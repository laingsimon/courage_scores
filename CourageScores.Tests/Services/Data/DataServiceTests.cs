using System.Globalization;
using System.Security.Cryptography;
using AutoFixture;
using CourageScores.Models.Dtos.Data;
using CourageScores.Models.Dtos.Identity;
using CourageScores.Repository;
using CourageScores.Services.Data;
using CourageScores.Services.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Configuration;
using Moq;
using NUnit.Framework;

namespace CourageScores.Tests.Services.Data;

[TestFixture]
public class DataServiceTests
{
    private readonly CancellationToken _token = CancellationToken.None;
    private DataService _dataService = null!;
    private Mock<Database> _database = null!;
    private Mock<IDataImporterFactory> _dataImporterFactory = null!;
    private Mock<ICosmosTableService> _cosmosTableService = null!;
    private Mock<IZipBuilderFactory> _zipBuilderFactory = null!;
    private Mock<IZipBuilder> _zipBuilder = null!;
    private Mock<IZipFileReader> _importZip = null!;
    private UserDto? _user;
    private ExportDataRequestDto _exportRequest = null!;
    private ITableAccessor[] _tables = Array.Empty<ITableAccessor>();
    private ImportDataRequestDto _importRequest = null!;
    private Mock<IDataImporter> _tableImporter = null!;
    private ExportMetaData _importMetaData = null!;
    private Mock<IConfiguration> _configuration = null!;
    private Mock<IDataBrowserRepository<SingleDataResultDto>> _dataBrowserRepository = null!;
    private Mock<IDataBrowserRepository<object>> _dataViewRepository = null!;
    private Mock<IBlobStorageRepository> _blobStorageRepository = null!;
    private HashSet<AccessOption> _access = null!;
    private Mock<IUserService> _userService = null!;
    private Mock<IDisposable>? _userSession;

    [SetUp]
    public void SetupEachTest()
    {
        var fixture = AutoFixture.Create();
        _database = fixture.FreezeMock<Database>();
        _userService = fixture.FreezeMock<IUserService>();
        _zipBuilderFactory = fixture.FreezeMock<IZipBuilderFactory>();
        _cosmosTableService = fixture.FreezeMock<ICosmosTableService>();
        _dataImporterFactory = fixture.FreezeMock<IDataImporterFactory>();
        var zipFileReaderFactory = fixture.FreezeMock<IZipFileReaderFactory>();
        _zipBuilder = fixture.FreezeMock<IZipBuilder>();
        _importZip = fixture.FreezeMock<IZipFileReader>();
        _tableImporter = fixture.FreezeMock<IDataImporter>();
        _configuration = fixture.FreezeMock<IConfiguration>();
        _dataBrowserRepository = fixture.FreezeMock<IDataBrowserRepository<SingleDataResultDto>>();
        _dataViewRepository = fixture.FreezeMock<IDataBrowserRepository<object>>();
        _blobStorageRepository = fixture.FreezeMock<IBlobStorageRepository>();
        var accessService = fixture.FreezeMock<IAccessService>();
        _access = [AccessOption.ExportData, AccessOption.ImportData];
        _exportRequest = new ExportDataRequestDto();
        _importRequest = new ImportDataRequestDto
        {
            Zip = new FormFile(new MemoryStream(), 0, 10, "name", "fileName.zip"),
            Password = "correct password",
        };
        _userSession = null;
        _user = new UserDto { Name = "USER" };
        _importMetaData = new ExportMetaData { Hostname = "HOST" };
        _userService.Setup(s => s.GetUser(_token)).ReturnsAsync(() => _user);
        _zipBuilderFactory.Setup(f => f.Create("USER", _exportRequest, _token)).ReturnsAsync(_zipBuilder.Object);
        _cosmosTableService.Setup(s => s.GetTables(It.IsAny<ExportDataRequestDto>(), _token)).Returns(() => TestUtilities.AsyncEnumerable(_tables));
        zipFileReaderFactory.Setup(f => f.Create(It.IsAny<Stream>(), "correct password")).ReturnsAsync(() => _importZip.Object);
        zipFileReaderFactory.Setup(f => f.Create(It.IsAny<Stream>(), It.Is<string>(p => p != "correct password"))).Throws(() => new CryptographicException("bad password"));
        _dataImporterFactory
            .Setup(f => f.Create(_importRequest, It.IsAny<ImportDataResultDto>(), It.IsAny<IAsyncEnumerable<TableDto>>()))
            .ReturnsAsync(_tableImporter.Object);
        _importZip.Setup(z => z.ReadJson<ExportMetaData>(ExportMetaData.FileName)).ReturnsAsync(_importMetaData);
        _importZip.Setup(z => z.HasFile(ExportMetaData.FileName)).Returns(true);
        _configuration.Setup(c => c["RestoreRequestToken"]).Returns("Correct");
        _configuration.Setup(c => c["BackupRequestToken"]).Returns("Correct");
        accessService
            .Setup(s => s.HasAccess(_user, It.IsAny<AccessOption>(), It.IsAny<UserAccessContext>(), _token))
            .ReturnsAsync((UserDto? _, AccessOption access, UserAccessContext _, CancellationToken _) => _access.Contains(access));
        _userService.Setup(s => s.Login(It.IsAny<UserDto>(), _token)).ReturnsAsync(() => (_userSession = new Mock<IDisposable>()).Object);

        _dataService = fixture.Create<DataService>();
    }

    [Test]
    public async Task ExportData_WhenNotLoggedIn_ReturnsUnsuccessful()
    {
        _user = null;

        var result = await _dataService.ExportData(_exportRequest, _token);

        result.AssertError("Not logged in");
    }

    [Test]
    public async Task ExportData_WhenNotPermitted_ReturnsUnsuccessful()
    {
        _access = _access.Without(AccessOption.ExportData);

        var result = await _dataService.ExportData(_exportRequest, _token);

        result.AssertError("Not permitted");
    }

    [Test]
    public async Task ExportData_WhenAnExceptionOccurs_ReturnsUnsuccessful()
    {
        _zipBuilderFactory.Setup(f => f.Create("USER", _exportRequest, _token)).Throws(() => new InvalidOperationException("some error"));

        var result = await _dataService.ExportData(_exportRequest, _token);

        result.AssertError("some error");
    }

    [Test]
    public async Task ExportData_WhenCreatingAZipWithAPassword_PassesCorrectPassword()
    {
        _exportRequest.Password = "password";

        await _dataService.ExportData(_exportRequest, _token);

        _zipBuilderFactory.Verify(f => f.Create("USER", _exportRequest, _token));
    }

    [Test]
    public async Task ExportData_WhenCreatingAZipWithoutAPassword_PassesNullPassword()
    {
        await _dataService.ExportData(_exportRequest, _token);

        _zipBuilderFactory.Verify(f => f.Create("USER", _exportRequest, _token));
    }

    [Test]
    public async Task ExportData_WhenTablesReturned_ExportsEachTable()
    {
        var table = new Mock<ITableAccessor>();
        _tables = [table.Object];

        await _dataService.ExportData(_exportRequest, _token);

        _cosmosTableService.Verify(s => s.GetTables(_exportRequest, _token));
        table.Verify(t => t.ExportData(_database.Object, It.IsAny<ExportDataResultDto>(), _zipBuilder.Object, _exportRequest, _token));
    }

    [Test]
    public async Task ExportData_WhenZipCreated_SetsZipInResult()
    {
        var zipBytes = new byte[] { 0, 1, 2 };
        _zipBuilder.Setup(z => z.CreateZip()).ReturnsAsync(zipBytes);
        SetupBackupTables();

        var result = await _dataService.ExportData(_exportRequest, _token);

        Assert.That(result.Success, Is.True);
        Assert.That(result.Result!.Zip, Is.SameAs(zipBytes));
    }

    [Test]
    public async Task ImportData_WhenNotLoggedIn_ReturnsUnsuccessful()
    {
        _user = null;

        var result = await _dataService.ImportData(_importRequest, _token);

        result.AssertError("Not logged in");
    }

    [Test]
    public async Task ImportData_WhenNotPermitted_ReturnsUnsuccessful()
    {
        _access = _access.Without(AccessOption.ImportData);

        var result = await _dataService.ImportData(_importRequest, _token);

        result.AssertError("Not permitted");
    }

    [Test]
    public async Task ImportData_WhenPasswordIncorrect_ReturnsUnsuccessful()
    {
        _importRequest.Password = "incorrect password";

        var result = await _dataService.ImportData(_importRequest, _token);

        result.AssertError("Password is incorrect");
    }

    [Test]
    public async Task ImportData_WhenNoZipFile_ReturnsUnsuccessful()
    {
        _importRequest.Zip = null;

        var result = await _dataService.ImportData(_importRequest, _token);

        result.AssertError("No zip file provided");
    }

    [Test]
    public async Task ImportData_WhenErrorOccurs_ReturnsUnsuccessful()
    {
        _importZip = new Mock<IZipFileReader>();
        _importZip.Setup(z => z.HasFile(It.IsAny<string>())).Returns(true);
        _importZip
            .Setup(z => z.ReadJson<ExportMetaData>(It.IsAny<string>()))
            .Throws(() => new InvalidOperationException("some error"));

        var result = await _dataService.ImportData(_importRequest, _token);

        result.AssertError("some error");
    }

    [Test]
    public async Task ImportData_WithoutMetaFile_ReturnsUnsuccessful()
    {
        _importZip.Setup(z => z.HasFile(ExportMetaData.FileName)).Returns(false);

        var result = await _dataService.ImportData(_importRequest, _token);

        result.AssertError("Zip file does not contain a meta.json file");
    }

    [Test]
    public async Task ImportData_WithV2PartialDataExportAndPurge_ReturnsUnsuccessful()
    {
        _importRequest.PurgeData = true;
        _importMetaData.RequestedTables.Add("TABLE 1", [Guid.Empty]);

        var result = await _dataService.ImportData(_importRequest, _token);

        result.AssertError("Purge is not permitted for partial data exports");
    }

    [Test]
    public async Task ImportData_WithPurgeDataRequested_PurgesData()
    {
        _importRequest.PurgeData = true;
        SetupImportMessage();
        _tableImporter
            .Setup(i => i.PurgeData(It.IsAny<IReadOnlyCollection<string>>(), _token))
            .Returns(TestUtilities.AsyncEnumerable("purge message1"));

        var result = await _dataService.ImportData(_importRequest, _token);

        _tableImporter.Verify(i => i.PurgeData(It.IsAny<IReadOnlyCollection<string>>(), _token));
        result.AssertSuccessful("Processing data from HOST exported on 01 Jan 0001 by ", "purge message1", "import message1");
    }

    [Test]
    public async Task ImportData_WithoutPurgeDataRequested_DoesNotPurgeData()
    {
        _importRequest.PurgeData = false;
        SetupImportMessage();

        var result = await _dataService.ImportData(_importRequest, _token);

        _tableImporter.Verify(i => i.PurgeData(It.IsAny<IReadOnlyCollection<string>>(), _token), Times.Never);
        result.AssertSuccessful("Processing data from HOST exported on 01 Jan 0001 by ", "import message1");
    }

    [Test]
    public async Task ImportData_WhenComplete_ImportsData()
    {
        SetupImportMessage();

        var result = await _dataService.ImportData(_importRequest, _token);

        _tableImporter.Verify(i => i.ImportData(It.IsAny<IReadOnlyCollection<string>>(), _importZip.Object, _token));
        result.AssertSuccessful("Processing data from HOST exported on 01 Jan 0001 by ", "import message1");
    }

    [TestCase("")]
    [TestCase(null)]
    public async Task BackupData_GivenNoRequestToken_ReturnsUnsuccessful(string requestToken)
    {
        var result = await _dataService.BackupData(GetBackupDataRequestDto(requestToken: requestToken), _token);

        result.AssertError("Invalid request token");
    }

    [TestCase("")]
    [TestCase(null)]
    public async Task BackupData_GivenNoIdentity_ReturnsUnsuccessful(string identity)
    {
        var result = await _dataService.BackupData(GetBackupDataRequestDto(identity: identity, requestToken: "correct"), _token);

        result.AssertError("Missing identity");
    }

    [TestCase("incorrect")]
    [TestCase("CoRReCT")]
    public async Task BackupData_GivenIncorrectRequestToken_ReturnsUnsuccessful(string requestToken)
    {
        var result = await _dataService.BackupData(GetBackupDataRequestDto(requestToken: requestToken), _token);

        result.AssertError("Invalid request token");
    }

    [Test]
    public async Task BackupData_GivenCorrectRequestToken_ReturnsSuccessfulAndPersistsToBlobStorage()
    {
        SetupBackupTables();
        _user = null;

        var result = await _dataService.BackupData(GetBackupDataRequestDto(), _token);

        result.AssertSuccessful();
        var now = DateTime.UtcNow.ToString("yyyy-MM-ddT", CultureInfo.InvariantCulture);
        _blobStorageRepository.Verify(r => r.Write("backup", It.IsRegex($@"Backup_{now}\d{{2}}-\d{{2}}\.zip"), result.Result!.Zip!, _token));
        _userService.Verify(s => s.Login(It.Is<UserDto>(u => u.AccessLevels.Keys.SequenceEqual(new[] { AccessOption.ExportData })), _token));
        _userSession?.Verify(s => s.Dispose());
    }

    [Test]
    public async Task BackupData_WhenLoggedIn_DoesNotImpersonate()
    {
        SetupBackupTables();

        var result = await _dataService.BackupData(GetBackupDataRequestDto(), _token);

        result.AssertSuccessful();
        _userService.Verify(s => s.Login(It.IsAny<UserDto>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.That(_userSession, Is.Null);
    }

    [Test]
    public async Task BackupData_GivenCorrectRequestToken_CreatesZipWithCorrectPassword()
    {
        _configuration.Setup(c => c["BackupPassword"]).Returns("ZipPassword");
        SetupBackupTables();
        _user = null;

        await _dataService.BackupData(GetBackupDataRequestDto(), _token);

        _zipBuilderFactory.Verify(f => f.Create("someone", It.Is<ExportDataRequestDto>(r => r.Password == "ZipPassword"), _token));
    }

    [TestCase("")]
    [TestCase(null)]
    public async Task RestoreData_GivenNoRequestToken_ReturnsUnsuccessful(string requestToken)
    {
        var result = await _dataService.RestoreData(GetRestoreDataRequestDto(requestToken: requestToken), _token);

        result.AssertError("Invalid request token");
    }

    [TestCase("")]
    [TestCase(null)]
    public async Task RestoreData_GivenNoIdentity_ReturnsUnsuccessful(string identity)
    {
        var result = await _dataService.RestoreData(GetRestoreDataRequestDto(identity: identity, requestToken: "correct"), _token);

        result.AssertError("Missing identity");
    }

    [TestCase("incorrect")]
    [TestCase("CoRReCT")]
    public async Task RestoreData_GivenIncorrectRequestToken_ReturnsUnsuccessful(string requestToken)
    {
        var result = await _dataService.RestoreData(GetRestoreDataRequestDto(requestToken: requestToken), _token);

        result.AssertError("Invalid request token");
    }

    [Test]
    public async Task RestoreData_GivenNoZipFile_ReturnsUnsuccessful()
    {
        var result = await _dataService.RestoreData(GetRestoreDataRequestDto(), _token);

        result.AssertError("No zip file provided");
    }

    [Test]
    public async Task RestoreData_GivenCorrectRequestToken_ImportsData()
    {
        var request = GetRestoreDataRequestDto(
            zip: new FormFile(new MemoryStream(), 0, 10, "name", "fileName.zip"),
            password: "correct password");
        _importZip.Setup(z => z.HasFile(It.IsAny<string>())).Returns(true);
        _dataImporterFactory
            .Setup(f => f.Create(request, It.IsAny<ImportDataResultDto>(), It.IsAny<IAsyncEnumerable<TableDto>>()))
            .ReturnsAsync(_tableImporter.Object);
        SetupImportMessage();
        _user = null;

        var result = await _dataService.RestoreData(request, _token);

        result.AssertSuccessful("Processing data from HOST exported on 01 Jan 0001 by ", "import message1");
        _userService.Verify(s => s.Login(It.Is<UserDto>(u => u.AccessLevels.Keys.SequenceEqual(new[] { AccessOption.ImportData })), _token));
        _userSession?.Verify(s => s.Dispose());
    }

    [Test]
    public async Task RestoreData_WhenLoggedIn_DoesNotImpersonate()
    {
        var request = GetRestoreDataRequestDto(
            zip: new FormFile(new MemoryStream(), 0, 10, "name", "fileName.zip"),
            password: "correct password");
        _importZip.Setup(z => z.HasFile(It.IsAny<string>())).Returns(true);
        _dataImporterFactory
            .Setup(f => f.Create(request, It.IsAny<ImportDataResultDto>(), It.IsAny<IAsyncEnumerable<TableDto>>()))
            .ReturnsAsync(_tableImporter.Object);
        SetupImportMessage();

        await _dataService.RestoreData(request, _token);

        _userService.Verify(s => s.Login(It.IsAny<UserDto>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.That(_userSession, Is.Null);
    }

    [Test]
    public async Task BrowseAllItems_WhenLoggedOut_ReturnsNotLoggedIn()
    {
        _user = null;

        var result = await _dataService.Browse("table", _token);

        result.AssertError("Not logged in");
    }

    [Test]
    public async Task BrowseAllItems_WhenNotPermitted_ReturnsNotPermitted()
    {
        _access = _access.Without(AccessOption.ExportData);

        var result = await _dataService.Browse("table", _token);

        result.AssertError("Not permitted");
    }

    [Test]
    public async Task BrowseAllItems_WhenTableEmpty_ReturnsTableMissing()
    {
        var result = await _dataService.Browse("", _token);

        result.AssertError("Table not supplied");
    }

    [Test]
    public async Task BrowseAllItems_WhenTableNotFound_ReturnsTableNotFound()
    {
        _dataBrowserRepository.Setup(r => r.TableExists("table", _token)).ReturnsAsync(false);

        var result = await _dataService.Browse("table", _token);

        result.AssertError("Table not found: table");
    }

    [Test]
    public async Task BrowseAllItems_WhenCalled_ReturnsAllItems()
    {
        var item = new SingleDataResultDto();
        _dataBrowserRepository.Setup(r => r.TableExists("table", _token)).ReturnsAsync(true);
        _dataBrowserRepository.Setup(r => r.GetAll("table", _token)).Returns(TestUtilities.AsyncEnumerable(item));

        var result = await _dataService.Browse("table", _token);

        Assert.That(result.Success, Is.True);
        Assert.That(result.Errors, Is.Empty);
        Assert.That(result.Result, Is.EquivalentTo([item]));
    }

    [Test]
    public async Task View_WhenLoggedOut_ReturnsNotLoggedIn()
    {
        _user = null;

        var result = await _dataService.View("table", Guid.NewGuid(), _token);

        result.AssertError("Not logged in");
    }

    [Test]
    public async Task View_WhenNotPermitted_ReturnsNotPermitted()
    {
        _access = _access.Without(AccessOption.ExportData);

        var result = await _dataService.View("table", Guid.NewGuid(), _token);

        result.AssertError("Not permitted");
    }

    [Test]
    public async Task View_WhenTableEmpty_ReturnsTableMissing()
    {
        var result = await _dataService.View("", Guid.NewGuid(), _token);

        result.AssertError("Table not supplied");
    }

    [Test]
    public async Task View_WhenTableNotFound_ReturnsTableNotFound()
    {
        var result = await _dataService.View("table", SetupDataView(tableExists: false), _token);

        result.AssertError("Table not found: table");
    }

    [Test]
    public async Task View_WhenRecordNotFound_ReturnsRecordNotFound()
    {
        var result = await _dataService.View("table", SetupDataView(), _token);

        result.AssertError("Record not found");
    }

    [Test]
    public async Task View_WhenItemFound_ReturnsData()
    {
        var item = new object();

        var result = await _dataService.View("table", SetupDataView(item), _token);

        Assert.That(result.Success, Is.True);
        Assert.That(result.Errors, Is.Empty);
        Assert.That(result.Result, Is.SameAs(item));
    }

    private static BackupDataRequestDto GetBackupDataRequestDto(string identity = "someone", string requestToken = "Correct")
    {
        return new BackupDataRequestDto
        {
            Identity = identity,
            RequestToken = requestToken,
        };
    }

    private static RestoreDataRequestDto GetRestoreDataRequestDto(string identity = "someone", string requestToken = "Correct", FormFile? zip = null, string? password = null)
    {
        return new RestoreDataRequestDto
        {
            Identity = identity,
            RequestToken = requestToken,
            Zip = zip,
            Password = password,
        };
    }

    private void SetupImportMessage(string message = "import message1")
    {
        _tableImporter
            .Setup(i => i.ImportData(It.IsAny<IReadOnlyCollection<string>>(), _importZip.Object, _token))
            .Returns(TestUtilities.AsyncEnumerable(message));
    }

    private Guid SetupDataView(object? item = null, bool tableExists = true)
    {
        var id = Guid.NewGuid();
        _dataViewRepository.Setup(r => r.TableExists("table", _token)).ReturnsAsync(tableExists);
        _dataViewRepository.Setup(r => r.GetItem("table", id, _token)).ReturnsAsync(() => item);

        return id;
    }

    private void SetupBackupTables()
    {
        var table = new Mock<ITableAccessor>();
        _tables = [table.Object];
        table
            .Setup(t => t.ExportData(It.IsAny<Database>(), It.IsAny<ExportDataResultDto>(), _zipBuilder.Object, It.IsAny<ExportDataRequestDto>(), _token))
            .Callback((Database _, ExportDataResultDto result, IZipBuilder _, ExportDataRequestDto _, CancellationToken _) => result.Tables.Add("TABLE", 0));
        _zipBuilderFactory.Setup(f => f.Create("someone", It.IsAny<ExportDataRequestDto>(), _token)).ReturnsAsync(_zipBuilder.Object);
    }
}
