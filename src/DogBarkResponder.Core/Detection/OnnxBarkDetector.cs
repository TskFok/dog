using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace DogBarkResponder.Core.Detection;

public sealed class OnnxBarkDetector : IBarkDetector, IDisposable
{
    private readonly InferenceSession _session;
    private readonly string[] _labels;
    private readonly BarkScoreSelector _scoreSelector;
    private readonly DetectionOptions _options;
    private readonly string _inputName;

    public OnnxBarkDetector(string modelPath, string classMapPath, DetectionOptions options)
    {
        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException("ONNX model file was not found.", modelPath);
        }

        if (!File.Exists(classMapPath))
        {
            throw new FileNotFoundException("Class map file was not found.", classMapPath);
        }

        _options = options;
        _labels = YamNetClassMap.LoadLabels(classMapPath);
        _scoreSelector = new BarkScoreSelector(options.TargetLabels);
        _session = new InferenceSession(modelPath);
        _inputName = _session.InputMetadata.Keys.FirstOrDefault()
            ?? throw new InvalidOperationException("ONNX model does not expose an input tensor.");
    }

    public ValueTask<DetectionResult> DetectAsync(
        ReadOnlyMemory<float> samples,
        DateTimeOffset capturedAt,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var input = new DenseTensor<float>(samples.ToArray(), GetInputDimensions(samples.Length));
        using var results = _session.Run([NamedOnnxValue.CreateFromTensor(_inputName, input)]);
        var scores = ReadScores(results);
        var detection = _scoreSelector.Select(_labels, scores, capturedAt, _options.Threshold);

        return ValueTask.FromResult(detection);
    }

    public void Dispose()
    {
        _session.Dispose();
    }

    private float[] ReadScores(IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results)
    {
        var scoreResult = results.FirstOrDefault(result => string.Equals(result.Name, "scores", StringComparison.OrdinalIgnoreCase))
            ?? results.FirstOrDefault(result => result.Value is Tensor<float>)
            ?? throw new InvalidOperationException("ONNX model did not return a float scores tensor.");

        var tensor = scoreResult.AsTensor<float>();
        var dimensions = tensor.Dimensions.ToArray();
        var values = tensor.ToArray();

        if (dimensions.Length == 1)
        {
            return values;
        }

        var classCount = dimensions[^1];
        var frameCount = values.Length / classCount;
        var averaged = new float[classCount];

        for (var frame = 0; frame < frameCount; frame++)
        {
            var frameOffset = frame * classCount;
            for (var labelIndex = 0; labelIndex < classCount; labelIndex++)
            {
                averaged[labelIndex] += values[frameOffset + labelIndex];
            }
        }

        if (frameCount == 0)
        {
            return averaged;
        }

        for (var labelIndex = 0; labelIndex < averaged.Length; labelIndex++)
        {
            averaged[labelIndex] /= frameCount;
        }

        return averaged;
    }

    private int[] GetInputDimensions(int sampleLength)
    {
        var modelDimensions = _session.InputMetadata[_inputName].Dimensions;
        if (modelDimensions.Length == 2)
        {
            return [1, sampleLength];
        }

        return [sampleLength];
    }
}
