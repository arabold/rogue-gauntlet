using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Unified spoken-cadence subtitle presenter used across both 2D storybook chronicle slides and 3D cutscene scenes.
/// Renders balanced centered per-word <c>HeaderLabel</c> rows over a soft bottom scrim, driven either by exact speaker
/// word timestamps (<see cref="CutsceneVoiceTrack"/>) or a natural-cadence heuristic fallback.
/// </summary>
[GlobalClass]
public partial class CutsceneCaptionBand : Control
{
	private struct SentenceTiming
	{
		public string RawText;
		public string[] Words;
		public float StartTime;
		public float[] WordStarts;
		public float[] WordFadeDurations;
		public float FadeOutStart;
		public float EndTime;
	}

	private static readonly StringName HeaderVariation = "HeaderLabel";
	private static readonly StringName FontThemeItem = "font";
	private static readonly StringName FontSizeThemeItem = "font_size";
	private static readonly StringName SeparationConstant = "separation";

	private const float NaturalWordStep = 0.22f;
	private const float NaturalWordFade = 0.34f;
	private const float NaturalCommaPause = 0.24f;
	private const float NaturalSentenceEndPause = 0.36f;
	private const float NaturalHold = 1.15f;
	private const float NaturalFinalHold = 1.45f;
	private const float NaturalFadeOut = 0.60f;
	private const float NaturalInterSentenceGap = 0.26f;

	[Export] public Control Scrim { get; set; }
	[Export] public Label HeadingLabel { get; set; }
	[Export] public VBoxContainer SentenceLines { get; set; }

	public bool IsShowing { get; private set; }
	public string ActiveHeading => HeadingLabel?.Text ?? "";
	public string ActiveText { get; private set; } = "";
	public int SentenceCount => _sentences.Length;
	public int ActiveSentenceIndex => _activeSentenceIndex;
	public string ActiveSentenceText => _activeSentenceIndex >= 0 && _activeSentenceIndex < _sentences.Length ? _sentences[_activeSentenceIndex].RawText : "";
	public int VisibleWordCount { get; private set; }

	private readonly List<Label> _wordLabels = [];
	private SentenceTiming[] _sentences = [];
	private int _activeSentenceIndex = -1;
	private float _duration = 4.0f;
	private float _elapsed;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		HideBand(immediate: true);
	}

	/// <summary>Displays <paramref name="caption"/> word-by-word over <paramref name="duration"/> seconds.</summary>
	public void ShowCaption(string caption, float duration, CutsceneVoiceTrack voiceTrack, string heading = "", float textDelay = 0.25f)
	{
		ActiveText = caption ?? "";
		if (string.IsNullOrWhiteSpace(ActiveText))
		{
			HideBand(immediate: true);
			return;
		}

		bool wasShowing = IsShowing;
		_duration = Mathf.Max(0.05f, duration);
		_elapsed = 0f;
		IsShowing = true;
		Visible = true;
		SetProcess(true);

		if (HeadingLabel != null)
		{
			HeadingLabel.Text = heading ?? "";
			HeadingLabel.Visible = !string.IsNullOrEmpty(heading);
		}

		if (Scrim != null && !wasShowing)
		{
			Color c = Colors.White;
			c.A = 0f;
			Scrim.Modulate = c;
		}

		_sentences = BuildSentenceTimeline(voiceTrack, ActiveText, _duration, textDelay);
		_activeSentenceIndex = -1;
		ClearSentenceNodes();
		UpdateSentenceDisplay();
	}

	/// <summary>Stops processing and clears the caption band.</summary>
	public void HideBand(bool immediate = false)
	{
		IsShowing = false;
		Visible = false;
		SetProcess(false);
		_sentences = [];
		_activeSentenceIndex = -1;
		VisibleWordCount = 0;
		ActiveText = "";
		ClearSentenceNodes();
		if (Scrim != null && immediate)
		{
			Scrim.Modulate = Colors.White;
		}
	}

	public override void _Process(double delta)
	{
		if (!IsShowing)
		{
			return;
		}

		_elapsed += (float)delta;
		if (Scrim != null)
		{
			float scrimIn = Mathf.Clamp(_elapsed / Mathf.Min(0.35f, _duration * 0.2f), 0f, 1f);
			Color c = Colors.White;
			c.A = Mathf.Max(Scrim.Modulate.A, scrimIn);
			Scrim.Modulate = c;
		}
		UpdateSentenceDisplay();
	}

	private static SentenceTiming[] BuildSentenceTimeline(CutsceneVoiceTrack voiceTrack, string caption, float duration, float textDelay)
	{
		string[] lines = caption.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (lines.Length == 0)
		{
			return [];
		}

		var sentenceWords = new List<(string RawText, string[] Words)>(lines.Length);
		int totalWords = 0;
		foreach (string line in lines)
		{
			string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
			if (words.Length == 0) continue;
			sentenceWords.Add((line, words));
			totalWords += words.Length;
		}
		if (sentenceWords.Count == 0)
		{
			return [];
		}

		if (voiceTrack?.WordStartTimes != null && voiceTrack.WordStartTimes.Length == totalWords)
		{
			return BuildSpeakerAlignedTimeline(voiceTrack, sentenceWords, duration, textDelay);
		}

		return BuildHeuristicTimeline(sentenceWords, textDelay, duration);
	}

	private static SentenceTiming[] BuildSpeakerAlignedTimeline(
		CutsceneVoiceTrack track,
		List<(string RawText, string[] Words)> sentenceWords,
		float duration,
		float textDelay)
	{
		float[] wordStartsAll = track.WordStartTimes;
		float[] wordEndsAll = track.WordEndTimes;
		float[] sentenceEndsAll = track.SentenceEndTimes;
		bool hasEnds = wordEndsAll != null && wordEndsAll.Length == wordStartsAll.Length;
		bool hasSentenceEnds = sentenceEndsAll != null && sentenceEndsAll.Length == sentenceWords.Count;

		int count = sentenceWords.Count;
		var raw = new SentenceTiming[count];
		int cursor = 0;
		float prevEnd = 0f;

		for (int s = 0; s < count; s++)
		{
			string[] words = sentenceWords[s].Words;
			float[] starts = new float[words.Length];
			float[] fades = new float[words.Length];
			for (int w = 0; w < words.Length; w++)
			{
				int g = cursor + w;
				starts[w] = wordStartsAll[g];
				fades[w] = hasEnds ? Mathf.Clamp(wordEndsAll[g] - wordStartsAll[g], 0.14f, 0.36f) : 0.24f;
			}

			int lastIdx = cursor + words.Length - 1;
			float spokenEnd = hasSentenceEnds
				? sentenceEndsAll[s]
				: (hasEnds ? wordEndsAll[lastIdx] : wordStartsAll[lastIdx] + 0.24f);
			spokenEnd = Mathf.Max(spokenEnd, starts[^1] + 0.08f);

			float startTime = s == 0 ? 0f : Mathf.Max(prevEnd, starts[0] - 0.04f);
			float fadeOutStart;
			float endTime;
			if (s < count - 1)
			{
				float nextStart = wordStartsAll[cursor + words.Length];
				float gap = Mathf.Max(0.05f, nextStart - spokenEnd);
				float hold = gap >= 0.30f ? Mathf.Clamp(gap * 0.42f, 0.10f, 0.60f) : gap * 0.35f;
				float fadeOut = gap >= 0.30f ? Mathf.Clamp(gap - hold - 0.06f, 0.16f, 0.45f) : Mathf.Max(0.03f, gap * 0.55f);
				fadeOutStart = spokenEnd + hold;
				endTime = fadeOutStart + fadeOut;
			}
			else
			{
				fadeOutStart = spokenEnd + 0.55f;
				endTime = fadeOutStart + 0.50f;
			}

			raw[s] = new SentenceTiming
			{
				RawText = sentenceWords[s].RawText,
				Words = words,
				StartTime = startTime,
				WordStarts = starts,
				WordFadeDurations = fades,
				FadeOutStart = fadeOutStart,
				EndTime = endTime,
			};
			prevEnd = endTime;
			cursor += words.Length;
		}

		float clampedDelay = Mathf.Max(0f, textDelay);
		float finalEnd = raw[^1].EndTime;
		float totalWithDelay = clampedDelay + finalEnd;
		if (totalWithDelay > 0.001f && duration < totalWithDelay * 0.85f)
		{
			float scale = duration / totalWithDelay;
			return ScaleTimeline(raw, scale, clampedDelay * scale);
		}
		if (clampedDelay > 0.001f)
		{
			return ScaleTimeline(raw, 1f, clampedDelay);
		}
		return raw;
	}

	private static SentenceTiming[] BuildHeuristicTimeline(
		List<(string RawText, string[] Words)> sentenceWords,
		float textDelay,
		float duration)
	{
		var raw = new SentenceTiming[sentenceWords.Count];
		float cursor = 0f;
		for (int s = 0; s < sentenceWords.Count; s++)
		{
			string[] words = sentenceWords[s].Words;
			float[] wordStarts = new float[words.Length];
			float[] wordFades = new float[words.Length];
			float wordTime = cursor;
			for (int w = 0; w < words.Length; w++)
			{
				wordStarts[w] = wordTime;
				wordFades[w] = NaturalWordFade;
				if (w < words.Length - 1)
				{
					wordTime += NaturalWordStep + PunctuationPause(words[w]);
				}
			}

			bool isLastSentence = s == sentenceWords.Count - 1;
			float revealEnd = wordStarts[words.Length - 1] + NaturalWordFade;
			float fadeOutStart = revealEnd + (isLastSentence ? NaturalFinalHold : NaturalHold);
			float endTime = fadeOutStart + NaturalFadeOut;

			raw[s] = new SentenceTiming
			{
				RawText = sentenceWords[s].RawText,
				Words = words,
				StartTime = cursor,
				WordStarts = wordStarts,
				WordFadeDurations = wordFades,
				FadeOutStart = fadeOutStart,
				EndTime = endTime,
			};

			cursor = isLastSentence ? endTime : endTime + NaturalInterSentenceGap;
		}

		float clampedDelay = Mathf.Max(0f, textDelay);
		float totalNatural = clampedDelay + cursor;
		float scale = totalNatural > 0.001f ? Mathf.Min(1f, duration / totalNatural) : 1f;
		return ScaleTimeline(raw, scale, clampedDelay * scale);
	}

	private static SentenceTiming[] ScaleTimeline(SentenceTiming[] raw, float scale, float offset)
	{
		var scaled = new SentenceTiming[raw.Length];
		for (int i = 0; i < raw.Length; i++)
		{
			SentenceTiming entry = raw[i];
			float[] scaledWords = new float[entry.WordStarts.Length];
			float[] scaledFades = new float[entry.WordFadeDurations.Length];
			for (int w = 0; w < entry.WordStarts.Length; w++)
			{
				scaledWords[w] = offset + entry.WordStarts[w] * scale;
				scaledFades[w] = Mathf.Max(0.005f, entry.WordFadeDurations[w] * scale);
			}
			scaled[i] = new SentenceTiming
			{
				RawText = entry.RawText,
				Words = entry.Words,
				StartTime = offset + entry.StartTime * scale,
				WordStarts = scaledWords,
				WordFadeDurations = scaledFades,
				FadeOutStart = offset + entry.FadeOutStart * scale,
				EndTime = offset + entry.EndTime * scale,
			};
		}
		return scaled;
	}

	private static float PunctuationPause(string word)
	{
		if (string.IsNullOrEmpty(word)) return 0f;
		char last = word[^1];
		if (last is ',' or ';' or '—' or ':') return NaturalCommaPause;
		if (last is '.' or '…' or '?' or '!') return NaturalSentenceEndPause;
		return 0f;
	}

	private void UpdateSentenceDisplay()
	{
		if (_sentences.Length == 0)
		{
			VisibleWordCount = 0;
			return;
		}

		int targetIndex = 0;
		for (int i = 1; i < _sentences.Length; i++)
		{
			if (_elapsed >= _sentences[i].StartTime)
			{
				targetIndex = i;
			}
		}

		if (targetIndex != _activeSentenceIndex)
		{
			_activeSentenceIndex = targetIndex;
			RebuildSentenceNodes(_sentences[targetIndex].Words);
		}

		SentenceTiming sentence = _sentences[_activeSentenceIndex];
		float sentenceFade = 1f;
		if (_elapsed >= sentence.FadeOutStart)
		{
			float fadeLen = Mathf.Max(0.005f, sentence.EndTime - sentence.FadeOutStart);
			sentenceFade = 1f - Mathf.Clamp((_elapsed - sentence.FadeOutStart) / fadeLen, 0f, 1f);
		}

		int visibleCount = 0;
		int count = Mathf.Min(_wordLabels.Count, sentence.WordStarts.Length);
		for (int i = 0; i < count; i++)
		{
			float wordAlpha = Mathf.Clamp((_elapsed - sentence.WordStarts[i]) / sentence.WordFadeDurations[i], 0f, 1f);
			float finalAlpha = wordAlpha * wordAlpha * (3f - 2f * wordAlpha) * sentenceFade;
			Label label = _wordLabels[i];
			Color modulate = label.Modulate;
			modulate.A = finalAlpha;
			label.Modulate = modulate;
			if (finalAlpha > 0.05f)
			{
				visibleCount++;
			}
		}
		VisibleWordCount = visibleCount;
	}

	private void RebuildSentenceNodes(string[] words)
	{
		ClearSentenceNodes();
		if (SentenceLines == null || words == null || words.Length == 0)
		{
			return;
		}

		Font font = GetThemeFont(FontThemeItem, HeaderVariation);
		int fontSize = GetThemeFontSize(FontSizeThemeItem, HeaderVariation);
		if (fontSize <= 0) fontSize = 44;

		float spaceWidth = font != null ? Mathf.Max(8f, font.GetStringSize(" ", HorizontalAlignment.Left, -1, fontSize).X) : 11f;
		int separation = Mathf.RoundToInt(spaceWidth);
		float maxWidth = Mathf.Clamp(GetViewportRect().Size.X - 420f, 480f, 1360f);

		float[] widths = new float[words.Length];
		for (int i = 0; i < words.Length; i++)
		{
			widths[i] = font != null ? font.GetStringSize(words[i], HorizontalAlignment.Left, -1, fontSize).X : words[i].Length * fontSize * 0.5f;
		}

		foreach ((int start, int end) in LayoutWordLines(widths, spaceWidth, maxWidth))
		{
			var row = new HBoxContainer
			{
				Alignment = BoxContainer.AlignmentMode.Center,
				MouseFilter = MouseFilterEnum.Ignore,
			};
			row.AddThemeConstantOverride(SeparationConstant, separation);
			SentenceLines.AddChild(row);

			for (int i = start; i <= end; i++)
			{
				Color hidden = Colors.White;
				hidden.A = 0f;
				var wordLabel = new Label
				{
					Text = words[i],
					ThemeTypeVariation = HeaderVariation,
					MouseFilter = MouseFilterEnum.Ignore,
					Modulate = hidden,
				};
				row.AddChild(wordLabel);
				_wordLabels.Add(wordLabel);
			}
		}
	}

	private static List<(int Start, int End)> LayoutWordLines(float[] widths, float spaceWidth, float maxWidth)
	{
		var greedy = new List<(int Start, int End)>();
		int lineStart = 0;
		float lineWidth = 0f;
		for (int i = 0; i < widths.Length; i++)
		{
			float add = i == lineStart ? widths[i] : spaceWidth + widths[i];
			if (i > lineStart && lineWidth + add > maxWidth)
			{
				greedy.Add((lineStart, i - 1));
				lineStart = i;
				lineWidth = widths[i];
			}
			else
			{
				lineWidth += add;
			}
		}
		greedy.Add((lineStart, widths.Length - 1));

		if (greedy.Count != 2 || widths.Length < 3)
		{
			return greedy;
		}

		int bestSplit = greedy[0].End;
		float bestDiff = float.MaxValue;
		for (int split = 0; split < widths.Length - 1; split++)
		{
			float leftW = MeasureSpan(widths, 0, split, spaceWidth);
			float rightW = MeasureSpan(widths, split + 1, widths.Length - 1, spaceWidth);
			if (leftW <= maxWidth && rightW <= maxWidth)
			{
				float diff = Mathf.Abs(leftW - rightW);
				if (diff < bestDiff)
				{
					bestDiff = diff;
					bestSplit = split;
				}
			}
		}
		return [(0, bestSplit), (bestSplit + 1, widths.Length - 1)];
	}

	private static float MeasureSpan(float[] widths, int start, int end, float spaceWidth)
	{
		float total = 0f;
		for (int i = start; i <= end; i++)
		{
			total += widths[i];
			if (i > start) total += spaceWidth;
		}
		return total;
	}

	private void ClearSentenceNodes()
	{
		_wordLabels.Clear();
		if (SentenceLines == null) return;
		foreach (Node child in SentenceLines.GetChildren())
		{
			SentenceLines.RemoveChild(child);
			child.QueueFree();
		}
	}
}