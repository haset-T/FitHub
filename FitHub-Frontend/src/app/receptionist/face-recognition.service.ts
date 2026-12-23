import { Injectable } from '@angular/core';
import * as faceapi from '@vladmandic/face-api';
import { FaceDescriptorItem } from './face-descriptor.service';

export interface FaceDetectionResult {
  descriptor: Float32Array;
  score: number;
  boxWidth: number;
  boxHeight: number;
  qualityOk: boolean;
  qualityHint: string;
}

export interface FaceMatchResult {
  item: FaceDescriptorItem;
  distance: number;
}

const MODELS_URI = '/assets/models';
const MATCH_THRESHOLD = 0.5;
const MIN_FACE_RATIO = 0.16;

@Injectable({ providedIn: 'root' })
export class FaceRecognitionService {
  private loadPromise: Promise<void> | null = null;
  private isLoaded = false;

  readonly matchThreshold = MATCH_THRESHOLD;
  readonly modelVersion = 'faceapi-tiny-128';

  async ensureModelsLoaded(): Promise<void> {
    if (this.isLoaded) return;
    if (!this.loadPromise) {
      this.loadPromise = Promise.all([
        faceapi.nets.tinyFaceDetector.loadFromUri(MODELS_URI),
        faceapi.nets.faceLandmark68TinyNet.loadFromUri(MODELS_URI),
        faceapi.nets.faceRecognitionNet.loadFromUri(MODELS_URI)
      ])
        .then(() => {
          this.isLoaded = true;
        })
        .catch(err => {
          this.loadPromise = null;
          throw err;
        });
    }
    return this.loadPromise;
  }

  async detectSingleFace(video: HTMLVideoElement): Promise<FaceDetectionResult | null> {
    await this.ensureModelsLoaded();

    const options = new faceapi.TinyFaceDetectorOptions({
      inputSize: 320,
      scoreThreshold: 0.5
    });

    const detection = await faceapi
      .detectSingleFace(video, options)
      .withFaceLandmarks(true)
      .withFaceDescriptor();

    if (!detection) {
      return null;
    }

    const box = detection.detection.box;
    const minVideoDim = Math.min(video.videoWidth || 1, video.videoHeight || 1);
    const faceRatio = Math.min(box.width, box.height) / minVideoDim;
    const score = detection.detection.score;

    let qualityOk = true;
    let qualityHint = 'Good face position.';

    if (faceRatio < MIN_FACE_RATIO) {
      qualityOk = false;
      qualityHint = 'Move closer to the camera.';
    } else if (score < 0.65) {
      qualityOk = false;
      qualityHint = 'Improve lighting and face the camera directly.';
    }

    return {
      descriptor: detection.descriptor,
      score,
      boxWidth: box.width,
      boxHeight: box.height,
      qualityOk,
      qualityHint
    };
  }

  matchDescriptor(
    descriptor: Float32Array,
    known: FaceDescriptorItem[]
  ): FaceMatchResult | null {
    if (known.length === 0) return null;

    let bestItem: FaceDescriptorItem | null = null;
    let bestDistance = Number.POSITIVE_INFINITY;

    for (const item of known) {
      if (!item.descriptor || item.descriptor.length !== descriptor.length) continue;
      const distance = faceapi.euclideanDistance(descriptor, item.descriptor);
      if (distance < bestDistance) {
        bestDistance = distance;
        bestItem = item;
      }
    }

    if (!bestItem || bestDistance > MATCH_THRESHOLD) {
      return null;
    }

    return { item: bestItem, distance: bestDistance };
  }
}
