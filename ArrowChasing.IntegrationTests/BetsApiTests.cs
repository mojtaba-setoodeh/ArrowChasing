
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using NUnit.Framework;

namespace ArrowChasing.IntegrationTests;

[TestFixture]
public class BetsApiTests
{
	private WebApplicationFactory<Program> _factory = null!;
	private HttpClient _client = null!;

	[SetUp]
	public void SetUp()
	{
		_factory = new WebApplicationFactory<Program>();
		_client = _factory.CreateClient();
	}

	[TearDown]
	public void TearDown()
	{
		_client.Dispose();
		_factory.Dispose();
	}

	[Test]
	public async Task PlaceBet_ValidRequest_ReturnsSuccess()
	{
		var request = new
		{
			totalStake = 10m,
			blockIds = new[] { 1, 2, 3 }
		};

		var response = await _client.PostAsJsonAsync(
			"/api/bets",
			request);

		Assert.That(
			response.StatusCode,
			Is.EqualTo(HttpStatusCode.OK)
				.Or.EqualTo(HttpStatusCode.Created));

		using var json = JsonDocument.Parse(
			await response.Content.ReadAsStringAsync());

		Assert.Multiple(() =>
		{
			Assert.That(
				json.RootElement.GetProperty("id").GetGuid(),
				Is.Not.EqualTo(Guid.Empty));

			Assert.That(
				json.RootElement.GetProperty("totalStake")
					.GetDecimal(),
				Is.EqualTo(10m));

			Assert.That(
				json.RootElement.GetProperty("selections")
					.GetArrayLength(),
				Is.EqualTo(3));
		});
	}

	[TestCase(0)]
	[TestCase(-1)]
	[TestCase(-100)]
	public async Task PlaceBet_InvalidStake_ReturnsBadRequest(
		decimal stake)
	{
		var response = await _client.PostAsJsonAsync(
			"/api/bets",
			new
			{
				totalStake = stake,
				blockIds = new[] { 1 }
			});

		Assert.That(
			response.StatusCode,
			Is.EqualTo(HttpStatusCode.BadRequest));
	}

	[Test]
	public async Task PlaceBet_DuplicateBlocks_ReturnsBadRequest()
	{
		var response = await _client.PostAsJsonAsync(
			"/api/bets",
			new
			{
				totalStake = 10m,
				blockIds = new[] { 3, 3 }
			});

		Assert.That(
			response.StatusCode,
			Is.EqualTo(HttpStatusCode.BadRequest));
	}

	[TestCase(-1)]
	[TestCase(25)]
	[TestCase(100)]
	public async Task PlaceBet_InvalidBlockId_ReturnsBadRequest(
		int blockId)
	{
		var response = await _client.PostAsJsonAsync(
			"/api/bets",
			new
			{
				totalStake = 10m,
				blockIds = new[] { blockId }
			});

		Assert.That(
			response.StatusCode,
			Is.EqualTo(HttpStatusCode.BadRequest));
	}

	[Test]
	public async Task PlaceBet_EmptyBlockSelection_ReturnsBadRequest()
	{
		var response = await _client.PostAsJsonAsync(
			"/api/bets",
			new
			{
				totalStake = 10m,
				blockIds = Array.Empty<int>()
			});

		Assert.That(
			response.StatusCode,
			Is.EqualTo(HttpStatusCode.BadRequest));
	}

	[Test]
	public async Task GetBet_ExistingBet_ReturnsSameBet()
	{
		var postResponse = await _client.PostAsJsonAsync(
			"/api/bets",
			new
			{
				totalStake = 15m,
				blockIds = new[] { 4, 8 }
			});

		Assert.That(
			postResponse.IsSuccessStatusCode,
			Is.True);

		using var createdJson = JsonDocument.Parse(
			await postResponse.Content.ReadAsStringAsync());

		var betId = createdJson.RootElement
			.GetProperty("id")
			.GetGuid();

		var getResponse = await _client.GetAsync(
			$"/api/bets/{betId}");

		Assert.That(
			getResponse.StatusCode,
			Is.EqualTo(HttpStatusCode.OK));

		using var retrievedJson = JsonDocument.Parse(
			await getResponse.Content.ReadAsStringAsync());

		Assert.Multiple(() =>
		{
			Assert.That(
				retrievedJson.RootElement
					.GetProperty("id")
					.GetGuid(),
				Is.EqualTo(betId));

			Assert.That(
				retrievedJson.RootElement
					.GetProperty("totalStake")
					.GetDecimal(),
				Is.EqualTo(15m));

			Assert.That(
				retrievedJson.RootElement
					.GetProperty("selections")
					.GetArrayLength(),
				Is.EqualTo(2));
		});
	}

	[Test]
	public async Task GetBet_UnknownId_ReturnsNotFound()
	{
		var response = await _client.GetAsync(
			$"/api/bets/{Guid.NewGuid()}");

		Assert.That(
			response.StatusCode,
			Is.EqualTo(HttpStatusCode.NotFound));
	}
}