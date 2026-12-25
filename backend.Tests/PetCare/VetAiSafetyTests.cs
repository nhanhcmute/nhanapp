using ECommerceAI.DTOs.VetAi;
using ECommerceAI.Services.Implementations;
using Xunit;

namespace backend.Tests.PetCare
{
    public class VetAiSafetyTests
    {
        private const string MildJson = "{\"urgency\":\"home\",\"confidence\":\"high\",\"summary\":\"Có thể do ăn lạ.\",\"possible_causes\":[\"Đầy bụng\"],\"home_care\":[\"Cho nghỉ ngơi\"],\"watch_for\":[\"Nôn liên tục\"],\"questions\":[]}";

        private static VetAiChatRequest Req(string? duration = "lt24h", int? months = 24, params string[] symptoms) => new()
        {
            Lang = "vi",
            DurationCode = duration,
            AgeMonths = months,
            SymptomCodes = symptoms.ToList(),
            Pet = new VetAiPetInfo { Name = "Bông", Species = "Chó", Age = "2 năm" },
        };

        [Fact]
        public void LongLastingSymptomsAreRaisedToVetSoon()
        {
            var r = GroqVetAiService.BuildResponse(MildJson, Req("gt1w", 24, "vomiting"), "vi", "Bông");
            Assert.Equal("vet_soon", r.Urgency);
            Assert.NotNull(r.EscalationReason);
        }

        [Fact]
        public void YoungPetWithSymptomIsRaisedToVetSoon()
        {
            var r = GroqVetAiService.BuildResponse(MildJson, Req("lt24h", 3, "diarrhea"), "vi", "Bông");
            Assert.Equal("vet_soon", r.Urgency);
        }

        [Fact]
        public void SafetyRulesNeverLowerUrgency()
        {
            var json = MildJson.Replace("\"home\"", "\"emergency\"");
            var r = GroqVetAiService.BuildResponse(json, Req("lt24h", 36, "skin"), "vi", "Bông");
            Assert.Equal("emergency", r.Urgency);
            Assert.True(r.Emergency);
        }

        [Fact]
        public void MissingInformationLowersConfidence()
        {
            var req = new VetAiChatRequest { Lang = "vi" }; // không biết thú cưng, không biết thời gian
            var r = GroqVetAiService.BuildResponse(MildJson, req, "vi", "bé");
            Assert.Equal("low", r.Confidence);
        }

        [Fact]
        public void CompleteInformationKeepsHighConfidence()
        {
            var r = GroqVetAiService.BuildResponse(MildJson, Req("lt24h", 36), "vi", "Bông");
            Assert.Equal("high", r.Confidence);
            Assert.Equal("home", r.Urgency);
        }

        [Fact]
        public void NonJsonAnswerIsKeptButNeverClaimsUrgency()
        {
            var r = GroqVetAiService.BuildResponse("Bé nên nghỉ ngơi nhé.", Req(), "vi", "Bông");
            Assert.Null(r.Urgency);
            Assert.Equal("low", r.Confidence);
            Assert.Contains("nghỉ ngơi", r.Reply);
        }

        [Fact]
        public void UnknownUrgencyFallsBackToMonitorNotHome()
        {
            var json = MildJson.Replace("\"home\"", "\"banana\"");
            var r = GroqVetAiService.BuildResponse(json, Req(), "vi", "Bông");
            Assert.Equal("monitor", r.Urgency);
        }
    }
}
