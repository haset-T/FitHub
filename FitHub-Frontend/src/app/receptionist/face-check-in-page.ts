import { DatePipe, DecimalPipe } from '@angular/common';
import {
  Component,
  ElementRef,
  HostListener,
  OnDestroy,
  OnInit,
  ViewChild,
  inject,
  signal
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  Subject,
  Subscription,
  catchError,
  debounceTime,
  distinctUntilChanged,
  of,
  switchMap,
  tap
} from 'rxjs';

import {
  CheckInItem,
  CheckInLookupItem,
  CheckInLookupStatus,
  CheckInService
} from './check-in.service';
import {
  FaceDescriptorItem,
  FaceDescriptorService
} from './face-descriptor.service';
import {
  FaceDetectionResult,
  FaceRecognitionService
} from './face-recognition.service';

@Component({
  selector: 'app-face-check-in-page',
  imports: [FormsModule, DatePipe, DecimalPipe, RouterLink],
  templateUrl: './face-check-in-page.html',
  styleUrl: './face-check-in-page.css'
})
export class FaceCheckInPage implements OnInit, OnDestroy {
  private checkInService = inject(CheckInService);
  private descriptorService = inject(FaceDescriptorService);
  private recognition = inject(FaceRecognitionService);

  private stream: MediaStream | null = null;
  private scanTimer: ReturnType<typeof setInterval> | null = null;
  private successTimer?: ReturnType<typeof setTimeout>;
  private isScanningTick = false;

  private search$ = new Subject<string>();
  private searchSub?: Subscription;

  @ViewChild('videoEl') private videoEl?: ElementRef<HTMLVideoElement>;

  protected readonly todayEthiopia = new Intl.DateTimeFormat('en-US', {
    timeZone: 'Africa/Addis_Ababa',
    weekday: 'short',
    month: 'short',
    day: 'numeric',
    year: 'numeric'
  }).format(new Date());

  protected readonly mode = signal<'checkin' | 'enroll'>('checkin');
  protected readonly modelsState = signal<'loading' | 'ready' | 'error'>('loading');
  protected readonly modelsError = signal('');

  protected readonly cameraState = signal<'idle' | 'starting' | 'ready' | 'error'>('idle');
  protected readonly cameraError = signal('');
  protected readonly facingMode = signal<'user' | 'environment'>('user');

  protected readonly descriptors = signal<FaceDescriptorItem[]>([]);
  protected readonly isDescriptorsLoading = signal(true);
  protected readonly descriptorsError = signal('');

  protected readonly liveHint = signal('Position a face inside the frame.');
  protected readonly matchedMember = signal<CheckInLookupItem | null>(null);
  protected readonly matchedDistance = signal<number | null>(null);
  protected readonly isLookingUpMatch = signal(false);

  protected readonly isSubmitting = signal(false);
  protected readonly actionError = signal('');
  protected readonly successMessage = signal('');

  // Enrollment state
  protected readonly enrollQuery = signal('');
  protected readonly enrollResults = signal<CheckInLookupItem[]>([]);
  protected readonly enrollSelected = signal<CheckInLookupItem | null>(null);
  protected readonly isEnrollSearching = signal(false);
  protected readonly enrollError = signal('');
  protected readonly capturedDetection = signal<FaceDetectionResult | null>(null);
  protected readonly isCapturing = signal(false);
  protected readonly isSavingDescriptor = signal(false);

  // Today's check-ins + modals
  protected readonly todayCount = signal(0);
  protected readonly todayList = signal<CheckInItem[]>([]);
  protected readonly isTodayLoading = signal(true);
  protected readonly todayError = signal('');
  protected readonly freezeModalItem = signal<CheckInLookupItem | null>(null);
  protected readonly undoModalItem = signal<CheckInItem | null>(null);
  protected readonly isUndoing = signal(false);
  protected readonly undoError = signal('');

  ngOnInit() {
    this.loadToday();
    this.loadDescriptors();
    this.initModelsAndCamera();

    this.searchSub = this.search$
      .pipe(
        debounceTime(250),
        distinctUntilChanged(),
        tap(q => {
          this.enrollError.set('');
          if (!q.trim()) {
            this.isEnrollSearching.set(false);
            this.enrollResults.set([]);
            this.enrollSelected.set(null);
            this.capturedDetection.set(null);
          } else {
            this.isEnrollSearching.set(true);
          }
        }),
        switchMap(q => {
          const trimmed = q.trim();
          if (!trimmed) return of(null);
          return this.checkInService.lookup(trimmed, 8).pipe(
            catchError(() => {
              this.enrollError.set("Couldn't search customers right now.");
              this.isEnrollSearching.set(false);
              return of(null);
            })
          );
        })
      )
      .subscribe(res => {
        if (!res) return;
        this.isEnrollSearching.set(false);
        this.enrollResults.set(res.items);
      });
  }

  ngOnDestroy() {
    this.stopScanning();
    this.stopCamera();
    this.searchSub?.unsubscribe();
    if (this.successTimer) clearTimeout(this.successTimer);
  }

  @HostListener('document:keydown.escape')
  protected onEscape() {
    if (this.freezeModalItem()) {
      this.closeFreezeModal();
    } else if (this.undoModalItem()) {
      this.closeUndoModal();
    }
  }

  protected setMode(next: 'checkin' | 'enroll') {
    this.mode.set(next);
    this.actionError.set('');
    this.enrollError.set('');
    this.capturedDetection.set(null);
    if (next === 'checkin') {
      this.liveHint.set('Position a face inside the frame.');
    } else {
      this.matchedMember.set(null);
      this.matchedDistance.set(null);
      this.liveHint.set('Select a member, center their face, then capture.');
    }
  }

  protected async initModelsAndCamera() {
    this.modelsState.set('loading');
    this.modelsError.set('');
    try {
      await this.recognition.ensureModelsLoaded();
      this.modelsState.set('ready');
    } catch {
      this.modelsState.set('error');
      this.modelsError.set(
        'Face models could not be loaded from /assets/models. Please ensure the required model files are placed there.'
      );
    }

    await this.startCamera();
  }

  protected async startCamera() {
    this.stopCamera();
    this.cameraState.set('starting');
    this.cameraError.set('');

    if (!navigator.mediaDevices?.getUserMedia) {
      this.cameraState.set('error');
      this.cameraError.set(
        'Camera is not available in this browser. Use Manual Check-in instead.'
      );
      return;
    }

    try {
      const stream = await navigator.mediaDevices.getUserMedia({
        video: {
          facingMode: this.facingMode(),
          width: { ideal: 640 },
          height: { ideal: 480 }
        },
        audio: false
      });

      this.stream = stream;
      const video = this.videoEl?.nativeElement;
      if (video) {
        video.srcObject = stream;
        await video.play();
      }
      this.cameraState.set('ready');
      this.startScanning();
    } catch (err: unknown) {
      this.cameraState.set('error');
      const name = err instanceof DOMException ? err.name : '';
      if (name === 'NotAllowedError' || name === 'PermissionDeniedError') {
        this.cameraError.set(
          'Camera permission denied. Allow camera access in your browser settings, or use Manual Check-in.'
        );
      } else if (name === 'NotFoundError' || name === 'DevicesNotFoundError') {
        this.cameraError.set(
          'No camera found on this device. Use Manual Check-in instead.'
        );
      } else {
        this.cameraError.set(
          'Could not start the camera. Close other apps using it or use Manual Check-in.'
        );
      }
    }
  }

  protected async toggleCamera() {
    this.facingMode.update(m => (m === 'user' ? 'environment' : 'user'));
    await this.startCamera();
  }

  protected loadDescriptors() {
    this.isDescriptorsLoading.set(true);
    this.descriptorsError.set('');
    this.descriptorService.getAll().subscribe({
      next: items => {
        this.descriptors.set(items);
        this.isDescriptorsLoading.set(false);
      },
      error: () => {
        this.descriptorsError.set("Couldn't load registered faces.");
        this.isDescriptorsLoading.set(false);
      }
    });
  }

  protected loadToday() {
    this.isTodayLoading.set(true);
    this.todayError.set('');
    this.checkInService.getToday().subscribe({
      next: res => {
        this.todayCount.set(res.totalCount);
        this.todayList.set(res.items);
        this.isTodayLoading.set(false);
      },
      error: () => {
        this.todayError.set("We couldn't load today's check-ins.");
        this.isTodayLoading.set(false);
      }
    });
  }

  protected clearMatch() {
    this.matchedMember.set(null);
    this.matchedDistance.set(null);
    this.actionError.set('');
    this.liveHint.set('Position a face inside the frame.');
  }

  protected checkInMatched() {
    const member = this.matchedMember();
    if (!member || this.isSubmitting()) return;

    this.isSubmitting.set(true);
    this.actionError.set('');
    this.checkInService.create(member.customerRecordId, false, 'FaceId').subscribe({
      next: res => {
        this.isSubmitting.set(false);
        this.onCheckInSuccess(res.checkIn, res.todayCount, false);
      },
      error: err => {
        this.isSubmitting.set(false);
        if (err?.error?.requiresFreezeConfirmation) {
          this.freezeModalItem.set({
            ...member,
            freezePreview: err.error.freezePreview ?? member.freezePreview
          });
          return;
        }
        this.actionError.set(
          err?.error?.message || "Couldn't complete face check-in."
        );
      }
    });
  }

  protected openFreezeModal(member: CheckInLookupItem) {
    this.actionError.set('');
    this.freezeModalItem.set(member);
  }

  protected closeFreezeModal() {
    if (this.isSubmitting()) return;
    this.freezeModalItem.set(null);
  }

  protected confirmEndFreezeAndCheckIn() {
    const item = this.freezeModalItem();
    if (!item || this.isSubmitting()) return;
    this.isSubmitting.set(true);
    this.actionError.set('');

    this.checkInService.create(item.customerRecordId, true, 'FaceId').subscribe({
      next: res => {
        this.isSubmitting.set(false);
        this.freezeModalItem.set(null);
        this.onCheckInSuccess(res.checkIn, res.todayCount, res.freezeEnded);
      },
      error: err => {
        this.isSubmitting.set(false);
        this.actionError.set(
          err?.error?.message || "Couldn't end freeze and check in."
        );
      }
    });
  }

  protected onEnrollSearch(value: string) {
    this.enrollQuery.set(value);
    this.search$.next(value);
  }

  protected selectEnrollCustomer(item: CheckInLookupItem) {
    this.enrollSelected.set(item);
    this.capturedDetection.set(null);
    this.enrollError.set('');
  }

  protected async captureForEnrollment() {
    const video = this.videoEl?.nativeElement;
    if (!video || this.cameraState() !== 'ready' || this.modelsState() !== 'ready') return;

    this.isCapturing.set(true);
    this.enrollError.set('');
    this.capturedDetection.set(null);

    try {
      const result = await this.recognition.detectSingleFace(video);
      if (!result) {
        this.enrollError.set('No face detected. Face the camera clearly and try again.');
        return;
      }
      this.capturedDetection.set(result);
      if (!result.qualityOk) {
        this.enrollError.set(result.qualityHint);
      }
    } catch {
      this.enrollError.set('Failed to analyze the camera frame. Please try again.');
    } finally {
      this.isCapturing.set(false);
    }
  }

  protected saveEnrolledFace() {
    const member = this.enrollSelected();
    const detection = this.capturedDetection();
    if (!member || !detection || !detection.qualityOk || this.isSavingDescriptor()) return;

    this.isSavingDescriptor.set(true);
    this.enrollError.set('');

    this.descriptorService
      .save(
        member.customerRecordId,
        Array.from(detection.descriptor),
        this.recognition.modelVersion
      )
      .subscribe({
        next: res => {
          this.isSavingDescriptor.set(false);
          this.showSuccess(
            res.isUpdate
              ? `Face updated for ${member.fullName}.`
              : `Face registered for ${member.fullName}.`
          );
          this.capturedDetection.set(null);
          this.enrollSelected.set(null);
          this.enrollQuery.set('');
          this.enrollResults.set([]);
          this.loadDescriptors();
        },
        error: err => {
          this.isSavingDescriptor.set(false);
          this.enrollError.set(
            err?.error?.message || "Couldn't save face descriptor."
          );
        }
      });
  }

  protected openUndoModal(item: CheckInItem) {
    this.undoError.set('');
    this.undoModalItem.set(item);
  }

  protected closeUndoModal() {
    if (this.isUndoing()) return;
    this.undoModalItem.set(null);
  }

  protected confirmUndo() {
    const item = this.undoModalItem();
    if (!item || this.isUndoing()) return;
    this.isUndoing.set(true);
    this.undoError.set('');

    this.checkInService.undo(item.id).subscribe({
      next: res => {
        this.isUndoing.set(false);
        this.undoModalItem.set(null);
        this.todayCount.set(res.count);
        this.todayList.update(list => list.filter(x => x.id !== item.id));
      },
      error: err => {
        this.isUndoing.set(false);
        this.undoError.set(err?.error?.message || "Couldn't undo check-in.");
      }
    });
  }

  protected statusTone(status: CheckInLookupStatus): 'ok' | 'frozen' | 'warn' | 'bad' {
    switch (status) {
      case 'Eligible':
        return 'ok';
      case 'Frozen':
        return 'frozen';
      case 'NotStarted':
      case 'AlreadyCheckedIn':
        return 'warn';
      default:
        return 'bad';
    }
  }

  protected statusLabel(status: CheckInLookupStatus): string {
    switch (status) {
      case 'Eligible':
        return 'Can enter';
      case 'Frozen':
        return 'Frozen';
      case 'NotStarted':
        return 'Starts later';
      case 'AlreadyCheckedIn':
        return 'Already checked in';
      case 'Expired':
        return 'Expired';
      default:
        return 'No access';
    }
  }

  protected initials(name: string): string {
    const parts = name.trim().split(/\s+/).filter(Boolean);
    if (parts.length === 0) return '?';
    if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
  }

  private startScanning() {
    this.stopScanning();
    this.scanTimer = setInterval(() => void this.scanTick(), 800);
  }

  private stopScanning() {
    if (this.scanTimer) {
      clearInterval(this.scanTimer);
      this.scanTimer = null;
    }
  }

  private stopCamera() {
    if (this.stream) {
      this.stream.getTracks().forEach(t => t.stop());
      this.stream = null;
    }
  }

  private async scanTick() {
    if (
      this.isScanningTick ||
      this.mode() !== 'checkin' ||
      this.cameraState() !== 'ready' ||
      this.modelsState() !== 'ready' ||
      this.matchedMember() ||
      this.isLookingUpMatch() ||
      this.descriptors().length === 0
    ) {
      return;
    }

    const video = this.videoEl?.nativeElement;
    if (!video || video.readyState < 2) return;

    this.isScanningTick = true;
    try {
      const detection = await this.recognition.detectSingleFace(video);
      if (!detection) {
        this.liveHint.set('Position a face inside the frame.');
        return;
      }

      if (!detection.qualityOk) {
        this.liveHint.set(detection.qualityHint);
        return;
      }

      const match = this.recognition.matchDescriptor(detection.descriptor, this.descriptors());
      if (!match) {
        this.liveHint.set('No match found. Try again or use Manual Check-in.');
        return;
      }

      this.matchedDistance.set(match.distance);
      this.lookupMatchedCustomer(match.item);
    } catch {
      this.liveHint.set('Scanning paused briefly...');
    } finally {
      this.isScanningTick = false;
    }
  }

  private lookupMatchedCustomer(item: FaceDescriptorItem) {
    this.isLookingUpMatch.set(true);
    this.checkInService.lookup(item.phone || item.fullName, 5).subscribe({
      next: res => {
        this.isLookingUpMatch.set(false);
        const found = res.items.find(x => x.customerRecordId === item.customerRecordId) ?? res.items[0];
        if (found) {
          this.matchedMember.set(found);
          this.liveHint.set(`Matched ${found.fullName}`);
        } else {
          this.liveHint.set('Matched face, but member record was not found.');
        }
      },
      error: () => {
        this.isLookingUpMatch.set(false);
        this.liveHint.set('Could not verify member status. Try again.');
      }
    });
  }

  private onCheckInSuccess(checkIn: CheckInItem, count: number, freezeEnded: boolean) {
    this.todayCount.set(count);
    this.todayList.update(list => [checkIn, ...list]);
    this.matchedMember.set(null);
    this.matchedDistance.set(null);
    this.liveHint.set('Position a face inside the frame.');
    this.showSuccess(
      freezeEnded
        ? `${checkIn.fullName} — freeze ended & checked in.`
        : `${checkIn.fullName} checked in with Face!`
    );
  }

  private showSuccess(message: string) {
    this.successMessage.set(message);
    if (this.successTimer) clearTimeout(this.successTimer);
    this.successTimer = setTimeout(() => this.successMessage.set(''), 4000);
  }
}
